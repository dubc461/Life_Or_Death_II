import fs from 'node:fs';
import path from 'node:path';
import crypto from 'node:crypto';
import os from 'node:os';
import { spawn, spawnSync } from 'node:child_process';
import { fileURLToPath } from 'node:url';

const ASSETS_DIR = path.dirname(fileURLToPath(import.meta.url));
const REPO_BGM_DIR = path.join(ASSETS_DIR, 'bgm');
const FFMPEG = path.join(ASSETS_DIR, 'tools', 'ffmpeg.exe');
const COPY_FILES = ['GROUND.RES', ...Array.from({ length: 18 }, (_, i) => `${i}.msn`)];
const AVI_FILES = ['Name.avi', 'END.AVI', 'M0.AVI', 'M1.AVI', 'M2.AVI', 'M3.AVI', 'M4.AVI'];
const BGM_TRACK_FILES = ['LordII_Track2.wav', 'LordII_Track3.wav'];

function parseArgs(args) {
  const options = {
    '--cd-root': process.env.LORD2_DISC_DIR,
    '--out-dir': 'cd_data',
    '--jobs': String(Math.min(4, os.cpus().length || 2)),
  };
  const seen = new Set();
  for (let i = 0; i < args.length; i++) {
    const key = args[i];
    if (seen.has(key)) throw new Error(`Duplicate option: ${key}`);
    seen.add(key);
    if (key === '--force' || key === '--verify-only') continue;
    if (!Object.hasOwn(options, key)) throw new Error(`Unknown option: ${key}`);
    const value = args[++i];
    if (!value?.trim() || value.startsWith('--')) throw new Error(`Missing value for ${key}`);
    options[key] = value;
  }
  const force = seen.has('--force');
  const verifyOnly = seen.has('--verify-only');
  if (force && verifyOnly) throw new Error('--force and --verify-only are mutually exclusive');
  if (!options['--cd-root']?.trim()) throw new Error('Pass --cd-root <discDir> or set LORD2_DISC_DIR');
  const jobs = Number(options['--jobs']);
  if (!/^\d+$/.test(options['--jobs']) || !Number.isSafeInteger(jobs) || jobs < 1) {
    throw new Error('--jobs must be a positive integer');
  }
  const cdRoot = fs.realpathSync.native(options['--cd-root']);
  if (!fs.statSync(cdRoot).isDirectory()) throw new Error(`Invalid disc directory: ${cdRoot}`);
  const outDir = path.resolve(options['--out-dir']);
  if (verifyOnly) {
    if (!fs.existsSync(outDir) || !fs.statSync(outDir).isDirectory()) throw new Error(`Missing output directory: ${outDir}`);
  } else {
    // Resolve junctions in the existing parent before creating any directories.
    let parent = outDir;
    while (!fs.existsSync(parent)) {
      const next = path.dirname(parent);
      if (next === parent) throw new Error(`Cannot resolve output directory: ${outDir}`);
      parent = next;
    }
    const resolved = path.resolve(fs.realpathSync.native(parent), path.relative(parent, outDir));
    const rel = path.relative(cdRoot, resolved);
    if (rel !== '..' && !rel.startsWith('..' + path.sep) && !path.isAbsolute(rel)) {
      throw new Error('Refusing to write to the disc directory or one of its subdirectories');
    }
  }
  return { cdRoot, outDir, force, verifyOnly, jobs };
}

// Index each input directory once. Reject ambiguous case variants.
function directory(dir) {
  const names = new Map();
  for (const name of fs.existsSync(dir) ? fs.readdirSync(dir) : []) {
    const key = name.toUpperCase();
    if (names.has(key)) throw new Error(`Ambiguous name ${name} in ${dir}`);
    names.set(key, name);
  }
  return (name) => path.join(dir, names.get(name.toUpperCase()) ?? name);
}

function sha256(bytes) {
  return crypto.createHash('sha256').update(bytes).digest('hex');
}

function sha256File(file) {
  const hash = crypto.createHash('sha256');
  const fd = fs.openSync(file, 'r');
  try {
    const buf = Buffer.alloc(1024 * 1024);
    let n;
    while ((n = fs.readSync(fd, buf, 0, buf.length, null)) > 0) hash.update(buf.subarray(0, n));
    return hash.digest('hex');
  } finally {
    fs.closeSync(fd);
  }
}

function checkRiff(buf, form) {
  if (buf.length < 12 || buf.toString('latin1', 0, 4) !== 'RIFF' ||
      buf.toString('latin1', 8, 12) !== form || buf.readUInt32LE(4) + 8 !== buf.length) {
    throw new Error('Invalid RIFF format or file length');
  }
}

function* chunks(buf, start = 12, end = buf.length, depth = 0) {
  if (depth > 4) throw new Error('Invalid RIFF nesting');
  for (let pos = start; pos < end;) {
    if (pos + 8 > end) throw new Error('Truncated RIFF chunk header');
    const code = buf.toString('latin1', pos, pos + 4);
    const size = buf.readUInt32LE(pos + 4);
    const offset = pos + 8;
    pos = offset + size + (size & 1);
    if (pos > end) throw new Error(`Invalid ${code} chunk length`);
    if (code === 'LIST' && size >= 4 && ['hdrl', 'strl', 'movi', 'rec '].includes(buf.toString('latin1', offset, offset + 4))) {
      yield* chunks(buf, offset + 4, offset + size, depth + 1);
    } else {
      yield { code, offset, size };
    }
  }
}

function checkTrack(buf) {
  checkRiff(buf, 'WAVE');
  let pcm = false, audio = false;
  for (const { code, offset, size } of chunks(buf)) {
    if (code === 'fmt ') {
      pcm = size >= 16 && buf.readUInt16LE(offset) === 1 && buf.readUInt16LE(offset + 2) === 2 &&
        buf.readUInt32LE(offset + 4) === 44100 && buf.readUInt32LE(offset + 8) === 176400 &&
        buf.readUInt16LE(offset + 12) === 4 && buf.readUInt16LE(offset + 14) === 16;
    } else if (code === 'data') {
      audio = size > 0 && size % 4 === 0;
    }
  }
  if (!pcm || !audio) throw new Error('Expected non-empty 44.1 kHz 16-bit stereo PCM');
}

function checkData(buf, name) {
  if (name === 'GROUND.RES') {
    if (buf.length < 37 || buf.toString('latin1', 0, 26) !== 'ResFileofZ.Yaoin1997.9V2.0') throw new Error('Invalid RES header');
    const count = buf.readUInt16LE(31), start = buf.readUInt32LE(33);
    if (!count || start < 37 + 25 * count || start > buf.length) throw new Error('Invalid RES directory');
    for (let i = 0; i < count; i++) {
      const pos = 37 + 25 * i;
      if (start + buf.readUInt32LE(pos + 21) + buf.readUInt32LE(pos + 13) > buf.length) throw new Error('Truncated RES data');
    }
  } else {
    if (buf.length < 0xa948 || buf.toString('latin1', 0, 24) !== 'LORD 2 SAVE FILE 1998.8\0' ||
        buf[0x20] !== 1 || buf.readUInt32LE(0xa934) !== 0xa948) throw new Error('Invalid MSN header');
    const map = buf.readUInt32LE(0xa938), stations = buf.readUInt32LE(0xa93c);
    const things = buf.readUInt32LE(0xa940), blueprints = buf.readUInt32LE(0xa944);
    if (map < 0xa948 + 6080 || stations !== map + 21 || things <= stations ||
        blueprints <= things || blueprints + 2 > buf.length) throw new Error('Invalid MSN section offsets');
  }
}

function inspectMovie(file, source, buf = fs.readFileSync(file)) {
  checkRiff(buf, 'AVI ');
  // Read the declared frame count and the original PCM sample bytes from
  // the RIFF records. Packet boundaries can change during a stream copy.
  let index = -1, type, codec, frames = 0, audioCode, bytes = 0;
  const pcm = crypto.createHash('sha256');
  for (const { code, offset, size } of chunks(buf)) {
    if (code === 'strh') {
      if (size < 36) throw new Error('Truncated AVI stream header');
      ++index;
      type = buf.toString('latin1', offset, offset + 4);
      if (type === 'vids') {
        const scale = buf.readUInt32LE(offset + 20);
        if (!scale || buf.readUInt32LE(offset + 24) !== 30 * scale) throw new Error('Expected 30 fps');
        frames = buf.readUInt32LE(offset + 32);
      }
    } else if (code === 'strf' && type === 'vids') {
      if (size < 40 || buf.readUInt32LE(offset + 4) !== 320 || buf.readUInt32LE(offset + 8) !== 160) {
        throw new Error('Expected a 320x160 AVI');
      }
      codec = buf.toString('latin1', offset + 16, offset + 20).toLowerCase();
      if (codec !== 'cvid' && (source || codec !== 'iv50')) throw new Error(`Invalid AVI codec: ${codec}`);
    } else if (code === 'strf' && type === 'auds') {
      if (size < 16 || buf.readUInt16LE(offset) !== 1 || buf.readUInt16LE(offset + 2) !== 1 ||
          buf.readUInt32LE(offset + 4) !== 22050 || buf.readUInt16LE(offset + 14) !== 16) {
        throw new Error('Expected 22.05 kHz mono 16-bit PCM audio');
      }
      audioCode = String(index).padStart(2, '0') + 'wb';
    } else if (code === audioCode) {
      bytes += size;
      pcm.update(buf.subarray(offset, offset + size));
    }
  }
  if (!codec || !frames || !bytes || bytes % 2) throw new Error('Invalid AVI streams');
  const audioHash = pcm.digest('hex');
  if (source && (frames !== source.frames || audioHash !== source.audioHash)) {
    throw new Error('AVI frame count or PCM audio differs from source');
  }

  // Fully decode both streams using the same bundled tool as the installer.
  const result = spawnSync(FFMPEG, [
    '-nostdin', '-v', 'error', '-xerror', '-nostats', '-progress', 'pipe:1', '-i', file,
    '-map', '0:v:0', '-map', '0:a:0', '-fps_mode', 'passthrough', '-f', 'null', '-',
  ], { windowsHide: true, encoding: 'utf8' });
  if (result.error) throw result.error;
  if (result.status !== 0 || result.stderr.trim()) throw new Error(`Decode failed: ${result.stderr.trim().slice(0, 300)}`);
  const decoded = Number([...result.stdout.matchAll(/^frame=(\d+)/gm)].at(-1)?.[1]);
  if (decoded !== frames) throw new Error(`Decoded ${decoded} of ${frames} frames`);
  return { frames, audioHash, description: `${codec} 320x160 30fps ${frames}f, pcm_s16le 22050Hz 1ch` };
}

function transcode(item, signal) {
  return new Promise((resolve, reject) => {
    const child = spawn(FFMPEG, [
      '-n', '-nostdin', '-hide_banner', '-loglevel', 'error', '-xerror', '-i', item.src,
      '-map', '0:v:0', '-map', '0:a:0', '-c:v', 'cinepak', '-qscale:v', '2', '-c:a', 'copy', item.tmp,
    ], { signal, windowsHide: true, stdio: ['ignore', 'ignore', 'pipe'] });
    let stderr = '', failure;
    child.stderr.on('data', (d) => { stderr = (stderr + d).slice(-2048); });
    child.once('error', (err) => { failure = err; });
    child.once('close', (code) => {
      if (failure) reject(failure);
      else if (code !== 0) reject(new Error(`ffmpeg failed for ${item.name} (code=${code}): ${stderr.trim()}`));
      else resolve();
    });
  });
}

async function encodeMovies(queue, jobs) {
  queue.sort((a, b) => b.sourceSize - a.sourceSize);
  const control = new AbortController();
  let failure;
  // Wait for all children to close before touching the staging directory.
  await Promise.all(Array.from({ length: Math.min(jobs, queue.length) }, async () => {
    while (!failure && queue.length) {
      const item = queue.shift();
      try {
        await transcode(item, control.signal);
        item.movie = inspectMovie(item.tmp, item.sourceMovie);
        item.hash = sha256File(item.tmp);
        console.log(`  ENCODED  ${item.name} ${item.movie.description}`);
      } catch (err) {
        if (!failure) {
          failure = new Error(`${item.name}: ${err.message}`);
          control.abort();
        }
      }
    }
  }));
  if (failure) throw failure;
}

// Do not replace any output until *all* copies and encodes pass verification.
async function publish(items, outDir, jobs) {
  const changed = items.filter((i) => i.replace);
  if (!changed.length) return;
  fs.mkdirSync(outDir, { recursive: true });
  const stage = fs.mkdtempSync(path.join(outDir, '.lord2-stage-'));
  let keepStage = false;
  const moved = [];
  try {
    for (const item of changed) {
      item.tmp = path.join(stage, item.name);
      if (item.kind !== 'avi') {
        fs.copyFileSync(item.src, item.tmp, fs.constants.COPYFILE_EXCL);
        if (sha256File(item.tmp) !== item.hash) throw new Error(`Copy mismatch: ${item.name}`);
      }
    }
    await encodeMovies(changed.filter((i) => i.kind === 'avi'), jobs);
    for (const item of changed) {
      const previous = fs.existsSync(item.dst) ? sha256File(item.dst) : null;
      if (previous !== item.previous) throw new Error(`Output changed during preparation: ${item.name}`);
      if (previous !== null) {
        item.backup = item.tmp + '.original';
        fs.renameSync(item.dst, item.backup);
      }
      moved.push(item);
      fs.renameSync(item.tmp, item.dst);
      item.published = true;
      if (sha256File(item.dst) !== item.hash) throw new Error(`Final hash mismatch: ${item.name}`);
    }
  } catch (err) {
    for (const item of moved.reverse()) {
      try {
        if (item.published) fs.renameSync(item.dst, item.tmp);
        if (item.backup) fs.renameSync(item.backup, item.dst);
      } catch (restoreError) {
        keepStage = true;
        console.error(`Rollback failed for ${item.name}. Retained ${stage}: ${restoreError.message}`);
      }
    }
    throw err;
  } finally {
    if (!keepStage) {
      for (const item of changed) {
        for (const f of [item.tmp, item.backup]) if (f && fs.existsSync(f)) fs.unlinkSync(f);
      }
      fs.rmdirSync(stage);
    }
  }
}

function checkSource(item) {
  if (!fs.statSync(item.src).isFile()) throw new Error('Expected a regular input file');
  const buf = fs.readFileSync(item.src);
  item.sourceSize = buf.length;
  item.sourceHash = sha256(buf);
  if (item.kind === 'data') checkData(buf, item.name);
  if (item.kind === 'avi') item.sourceMovie = inspectMovie(item.src, null, buf);
  if (item.kind === 'bgm') checkTrack(buf);
}

function checkOutput(item, force) {
  if (fs.existsSync(item.dst)) {
    if (!fs.lstatSync(item.dst).isFile()) throw new Error(`Expected a regular output file: ${item.dst}`);
    item.previous = sha256File(item.dst);
  } else item.previous = null;
  item.hash = item.sourceHash;
  if (force && item.src !== item.dst) return 'forced';
  if (item.previous === null) return 'missing';
  if (item.kind !== 'avi') return item.previous === item.sourceHash ? null : 'SHA-256 mismatch';
  try {
    item.movie = inspectMovie(item.dst, item.sourceMovie);
    item.hash = item.previous;
    return null;
  } catch (err) {
    if (err.code === 'ENOENT') throw err;
    return err.message;
  }
}

async function main(args) {
  if (args.includes('--help') || args.includes('-h')) {
    console.log('Usage: node prepare_cd_data.mjs [--cd-root <dir>] [--out-dir <dir>] [--force | --verify-only] [--jobs N]');
    console.log('Source defaults to LORD2_DISC_DIR. Output defaults to ./cd_data. --verify-only never writes.');
    return;
  }
  const { cdRoot, outDir, force, verifyOnly, jobs } = parseArgs(args);
  const start = Date.now();
  console.log(`CD root : ${cdRoot}\nOut dir : ${outDir}\nMode    : ${verifyOnly ? 'verify-only' : force ? 'force rebuild' : 'idempotent'} | jobs=${jobs}`);
  const input = directory(cdRoot);
  const cdda = directory(input('CDDA'));
  const output = directory(outDir);
  const items = [];
  for (const [kind, files] of [['data', COPY_FILES], ['avi', AVI_FILES], ['bgm', BGM_TRACK_FILES]]) {
    for (const name of files) {
      const src = kind === 'bgm'
        ? [cdda(name), input(name), path.join(REPO_BGM_DIR, name)].find((file) => fs.existsSync(file))
        : input(name);
      if (!src || !fs.existsSync(src)) throw new Error(`Missing input: ${name}`);
      items.push({ name, kind, src, dst: output(name) });
    }
  }
  const errors = { data: 0, avi: 0, bgm: 0 };
  for (const item of items) {
    try { checkSource(item); }
    catch (err) { throw new Error(`Invalid source ${item.name}: ${err.message}`); }
  }
  for (const item of items) {
    const reason = checkOutput(item, force);
    if (!reason) continue;
    if (verifyOnly) {
      errors[item.kind]++;
      console.error(`  FAIL     ${item.name}: ${reason}`);
    } else {
      item.replace = true;
      console.log(`  PREPARE  ${item.name}: ${reason}`);
    }
  }
  if (!verifyOnly) await publish(items, outDir, jobs);
  const totals = { data: 0, avi: 0, bgm: 0 };
  for (const item of items) {
    if (verifyOnly && (item.kind === 'avi' ? !item.movie : item.previous !== item.sourceHash)) continue;
    const size = fs.statSync(item.dst).size;
    totals[item.kind] += size;
    const action = verifyOnly ? 'OK' : item.replace ? 'UPDATED' : 'SKIP(OK)';
    console.log(`  ${action.padEnd(8)} ${item.name.padEnd(18)} ${String(size).padStart(10)} B sha256=${item.hash}${item.movie ? ' | ' + item.movie.description : ''}`);
  }
  const bgmCount = BGM_TRACK_FILES.length - errors.bgm;
  const seconds = ((Date.now() - start) / 1000).toFixed(2);
  console.log(`\nSUMMARY: dataFiles=${COPY_FILES.length} (${totals.data} B, err=${errors.data}), aviFiles=${AVI_FILES.length} (${totals.avi} B, err=${errors.avi}), bgmTracks=${bgmCount} (${totals.bgm} B, err=${errors.bgm}), total=${totals.data + totals.avi + totals.bgm} B, elapsed=${seconds}s`);
  if (Object.values(errors).some(Boolean)) process.exitCode = 1;
}

main(process.argv.slice(2)).catch((err) => {
  console.error('FATAL:', err.message);
  process.exitCode = 1;
});
