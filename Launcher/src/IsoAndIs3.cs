using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Lord2Shared;
using PatchConfig = Lord2Patch.PatchConfig;

namespace Lord2Dist
{
    public static class DiscConstants
    {
        public const string LauncherExeName = "Lord2Launcher.exe";
        public const string ShortcutName = "生死之间 II - 末日传说";
        public const long RequiredDiskBytes = 560L * 1024L * 1024L;

        public static long GetFreeSpaceBytes(string dir)
        {
            try
            {
                if (string.IsNullOrEmpty(dir)) return -1;
                string root = Path.GetPathRoot(Path.GetFullPath(dir));
                if (string.IsNullOrEmpty(root)) return -1;
                DriveInfo di = new DriveInfo(root);
                return di.AvailableFreeSpace;
            }
            catch
            {
                return -1;
            }
        }

        public static string FindCaseInsensitiveFile(string dir, string fileName)
        {
            if (string.IsNullOrEmpty(dir)) return null;
            string direct = Path.Combine(dir, fileName);
            if (File.Exists(direct)) return direct;
            if (!Directory.Exists(dir)) return null;
            try
            {
                return Directory.EnumerateFiles(dir).FirstOrDefault(path =>
                    string.Equals(Path.GetFileName(path), fileName, StringComparison.OrdinalIgnoreCase));
            }
            catch (IOException) { return null; }
            catch (UnauthorizedAccessException) { return null; }
        }

        public static bool PathsEqual(string a, string b)
        {
            if (string.IsNullOrEmpty(a) || string.IsNullOrEmpty(b)) return false;
            try
            {
                string fa = Path.GetFullPath(a).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                string fb = Path.GetFullPath(b).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                return string.Equals(fa, fb, StringComparison.OrdinalIgnoreCase);
            }
            catch
            {
                return false;
            }
        }

        public static void ClearReadOnly(string path)
        {
            try
            {
                if (!File.Exists(path)) return;
                FileAttributes attr = File.GetAttributes(path);
                if ((attr & FileAttributes.ReadOnly) != 0)
                {
                    File.SetAttributes(path, attr & ~FileAttributes.ReadOnly);
                }
            }
            catch { }
        }

        [ComImport]
        [Guid("00021401-0000-0000-C000-000000000046")]
        private class ShellLinkCoClass
        {
        }

        [ComImport]
        [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        [Guid("000214F9-0000-0000-C000-000000000046")]
        private interface IShellLinkW
        {
            void GetPath([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder path, int size, IntPtr findData, uint flags);
            void _GetIDList();
            void _SetIDList();
            void _GetDescription();
            void SetDescription([MarshalAs(UnmanagedType.LPWStr)] string pszName);
            void _GetWorkingDirectory();
            void SetWorkingDirectory([MarshalAs(UnmanagedType.LPWStr)] string pszDir);
            void _GetArguments();
            void _SetArguments();
            void _GetHotkey();
            void _SetHotkey();
            void _GetShowCmd();
            void _SetShowCmd();
            void _GetIconLocation();
            void SetIconLocation([MarshalAs(UnmanagedType.LPWStr)] string pszIconPath, int iIcon);
            void _SetRelativePath();
            void _Resolve();
            void SetPath([MarshalAs(UnmanagedType.LPWStr)] string pszFile);
        }

        internal static bool IsGameShortcut(string path, string gameDir)
        {
            if (!File.Exists(path) || string.IsNullOrWhiteSpace(gameDir)) return false;
            IShellLinkW link = (IShellLinkW)new ShellLinkCoClass();
            try
            {
                ((System.Runtime.InteropServices.ComTypes.IPersistFile)link).Load(path, 0);
                var target = new StringBuilder(32768);
                link.GetPath(target, target.Capacity, IntPtr.Zero, 4); // raw path, no resolution or search
                return PathsEqual(target.ToString(), Path.Combine(gameDir, LauncherExeName));
            }
            catch (COMException) { return false; }
            finally { Marshal.ReleaseComObject(link); }
        }

        public static void CreateShortcut(string lnkPath, string workingDir)
        {
            string targetPath = Path.Combine(workingDir, LauncherExeName);
            if (!File.Exists(targetPath)) throw new FileNotFoundException("未找到本地启动器。", targetPath);
            if (File.Exists(lnkPath) && !IsGameShortcut(lnkPath, workingDir))
                throw new IOException("同名快捷方式属于其他安装，已保留：" + lnkPath);
            string dir = Path.GetDirectoryName(lnkPath);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
            {
                Directory.CreateDirectory(dir);
            }
            IShellLinkW link = (IShellLinkW)new ShellLinkCoClass();
            try
            {
                link.SetPath(targetPath);
                link.SetWorkingDirectory(workingDir);
                link.SetDescription(ShortcutName);
                link.SetIconLocation(targetPath, 0);
                System.Runtime.InteropServices.ComTypes.IPersistFile pf =
                    (System.Runtime.InteropServices.ComTypes.IPersistFile)link;
                pf.Save(lnkPath, false);
            }
            finally
            {
                Marshal.ReleaseComObject(link);
            }
        }

        public static string GetStartMenuShortcutPath()
        {
            string smRoot = Environment.GetFolderPath(Environment.SpecialFolder.Programs);
            return Path.Combine(smRoot, ShortcutName, ShortcutName + ".lnk");
        }

        public static string GetDesktopShortcutPath()
        {
            string dtDir = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
            return Path.Combine(dtDir, ShortcutName + ".lnk");
        }
    }

    // Ported from Mark Adler's zlib/contrib/blast/blast.c (zlib License,
    // Copyright (C) 2003, 2012, 2013 Mark Adler) for PKWARE Data Compression
    // Library (DCL) explode decompression in pure managed C#.
    // See THIRD_PARTY_NOTICES.md at the repository root for the full notice.
    internal static class PkwareDcl
    {
        private const int MAXBITS = 13;

        private struct Huffman
        {
            public int[] Count;
            public int[] Symbol;
        }

        private static readonly Huffman LenCode = MakeHuffman(new byte[] { 2, 35, 36, 53, 38, 23 });
        private static readonly Huffman DistCode = MakeHuffman(new byte[] { 2, 20, 53, 230, 247, 151, 248 });
        private static readonly Huffman LitCode = MakeHuffman(new byte[] {
            11, 124, 8, 7, 28, 7, 188, 13, 76, 4, 10, 8, 12, 10, 12, 10, 8, 23, 8,
            9, 7, 6, 7, 8, 7, 6, 55, 8, 23, 24, 12, 11, 7, 9, 11, 12, 6, 7, 22, 5,
            7, 24, 6, 11, 9, 6, 7, 22, 7, 11, 38, 7, 9, 8, 25, 11, 8, 11, 9, 12,
            8, 12, 5, 38, 5, 38, 5, 11, 7, 5, 6, 21, 6, 10, 53, 8, 7, 24, 10, 27,
            44, 253, 253, 253, 252, 252, 252, 13, 12, 45, 12, 45, 12, 61, 12, 45,
            44, 173
        });

        private static readonly int[] LenBase = { 3, 2, 4, 5, 6, 7, 8, 9, 10, 12, 16, 24, 40, 72, 136, 264 };
        private static readonly int[] LenExtra = { 0, 0, 0, 0, 0, 0, 0, 0, 1, 2, 3, 4, 5, 6, 7, 8 };

        private static Huffman MakeHuffman(byte[] rep)
        {
            List<int> lengths = new List<int>(256);
            for (int r = 0; r < rep.Length; r++)
            {
                int count = (rep[r] >> 4) + 1;
                int len = rep[r] & 0x0f;
                for (int i = 0; i < count; i++) lengths.Add(len);
            }
            int[] cnt = new int[MAXBITS + 1];
            for (int i = 0; i < lengths.Count; i++) cnt[lengths[i]]++;
            int[] offs = new int[MAXBITS + 1];
            for (int l = 1; l < MAXBITS; l++) offs[l + 1] = offs[l] + cnt[l];
            int[] sym = new int[lengths.Count];
            for (int s = 0; s < lengths.Count; s++)
            {
                if (lengths[s] != 0) sym[offs[lengths[s]]++] = s;
            }
            Huffman h;
            h.Count = cnt;
            h.Symbol = sym;
            return h;
        }

        private sealed class BitReader
        {
            private readonly Stream _in;
            private readonly byte[] _buf = new byte[65536];
            private int _pos;
            private int _len;
            private int _remaining;
            private int _bitbuf;
            private int _bitcnt;

            public BitReader(Stream input, int compSize)
            {
                _in = input;
                _remaining = compSize;
            }

            public int ReadByteRaw()
            {
                if (_pos >= _len)
                {
                    if (_remaining <= 0) throw new EndOfStreamException("压缩流意外结束。");
                    int toRead = _remaining < _buf.Length ? _remaining : _buf.Length;
                    _len = _in.Read(_buf, 0, toRead);
                    if (_len <= 0) throw new EndOfStreamException("压缩流意外结束。");
                    _remaining -= _len;
                    _pos = 0;
                }
                return _buf[_pos++];
            }

            public int Bits(int need)
            {
                if (need == 0) return 0;
                int val = _bitbuf;
                while (_bitcnt < need)
                {
                    val |= ReadByteRaw() << _bitcnt;
                    _bitcnt += 8;
                }
                _bitbuf = val >> need;
                _bitcnt -= need;
                return val & ((1 << need) - 1);
            }

            public int Decode(Huffman h)
            {
                int code = 0;
                int first = 0;
                int index = 0;
                for (int len = 1; len <= MAXBITS; len++)
                {
                    if (_bitcnt == 0)
                    {
                        _bitbuf = ReadByteRaw();
                        _bitcnt = 8;
                    }
                    code |= (_bitbuf & 1) ^ 1;
                    _bitbuf >>= 1;
                    _bitcnt--;
                    int c = h.Count[len];
                    if (code - c < first)
                    {
                        return h.Symbol[index + (code - first)];
                    }
                    index += c;
                    first += c;
                    first <<= 1;
                    code <<= 1;
                }
                throw new InvalidDataException("无效的 PKWARE DCL Huffman 编码。");
            }
        }

        public static void ExplodeStream(Stream input, int compSize, Stream output, long expectedSize, Action<long> progress)
        {
            BitReader br = new BitReader(input, compSize);
            int lit = br.ReadByteRaw();
            int dict = br.ReadByteRaw();
            if ((lit != 0 && lit != 1) || dict < 4 || dict > 6)
            {
                throw new InvalidDataException("无效的 PKWARE DCL 流头: lit=" + lit + ", dict=" + dict);
            }

            const int WIN_MASK = 4095;
            byte[] window = new byte[4096];
            int winPos = 0;
            byte[] outBuf = new byte[65536];
            int outPos = 0;
            long total = 0;
            long lastReported = 0;

            while (true)
            {
                if (br.Bits(1) != 0)
                {
                    int sym = br.Decode(LenCode);
                    int len = LenBase[sym] + br.Bits(LenExtra[sym]);
                    if (len == 519) break;
                    int distBits = (len == 2) ? 2 : dict;
                    int dist = (br.Decode(DistCode) << distBits) + br.Bits(distBits) + 1;
                    if (dist > total)
                    {
                        throw new InvalidDataException("DCL 回溯距离超出已输出长度: " + dist + " > " + total);
                    }
                    for (int i = 0; i < len; i++)
                    {
                        byte b = window[(winPos - dist) & WIN_MASK];
                        window[winPos] = b;
                        winPos = (winPos + 1) & WIN_MASK;
                        outBuf[outPos++] = b;
                        if (outPos == outBuf.Length)
                        {
                            output.Write(outBuf, 0, outPos);
                            outPos = 0;
                        }
                        total++;
                    }
                }
                else
                {
                    byte b = (byte)(lit != 0 ? br.Decode(LitCode) : br.Bits(8));
                    window[winPos] = b;
                    winPos = (winPos + 1) & WIN_MASK;
                    outBuf[outPos++] = b;
                    if (outPos == outBuf.Length)
                    {
                        output.Write(outBuf, 0, outPos);
                        outPos = 0;
                    }
                    total++;
                }

                if (total > expectedSize) throw new InvalidDataException("解压内容超过安装包中记录的大小。");
                if (progress != null && total - lastReported >= 131072)
                {
                    progress(total - lastReported);
                    lastReported = total;
                }
            }

            if (outPos > 0)
            {
                output.Write(outBuf, 0, outPos);
            }
            if (progress != null && total > lastReported)
            {
                progress(total - lastReported);
            }
            if (total != expectedSize)
            {
                throw new InvalidDataException("解压大小不匹配: 实际 " + total + "，预期 " + expectedSize);
            }
        }
    }

    internal sealed class ArchiveEntry
    {
        public string Name;
        public uint UncompressedSize;
        public uint CompressedSize;
        public uint DataOffset;
        public ushort DosDate;
        public ushort DosTime;

        public DateTime GetTimestamp()
        {
            try
            {
                int year = ((DosDate >> 9) & 0x7f) + 1980;
                int month = (DosDate >> 5) & 0x0f;
                int day = DosDate & 0x1f;
                int hour = (DosTime >> 11) & 0x1f;
                int min = (DosTime >> 5) & 0x3f;
                int sec = (DosTime & 0x1f) * 2;
                if (month >= 1 && month <= 12 && day >= 1 && day <= 31 && hour <= 23 && min <= 59 && sec <= 59)
                {
                    return new DateTime(year, month, day, hour, min, sec, DateTimeKind.Local);
                }
            }
            catch { }
            return DateTime.Now;
        }
    }

    // Both InstallShield readers publish only approved game files into FileBatch.Stage.
    internal abstract class GameArchive
    {
        protected readonly Stream Source;
        internal readonly List<ArchiveEntry> Files = new List<ArchiveEntry>();
        private readonly HashSet<string> names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        protected GameArchive(Stream source) { Source = source; }

        protected void AddFile(ArchiveEntry entry)
        {
            FileBatch.CheckLeaf(entry.Name);
            if (!SupportedGame.CabinetFiles.Contains(entry.Name) || !names.Add(entry.Name))
                throw new InvalidDataException("安装包包含意外或重复的文件：" + entry.Name);
            if (entry.CompressedSize == 0 || entry.CompressedSize > int.MaxValue ||
                entry.UncompressedSize == 0 || entry.UncompressedSize > 128 * 1024 * 1024 ||
                (long)entry.DataOffset + entry.CompressedSize > Source.Length)
                throw new InvalidDataException("安装包文件长度或位置无效：" + entry.Name);
            Files.Add(entry);
        }

        internal void ExtractFile(ArchiveEntry entry, string targetDir, Action<long> progress)
        {
            string dest = Path.Combine(targetDir, entry.Name);
            Source.Position = entry.DataOffset;
            using (var output = new FileStream(dest, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                Unpack(entry, output, progress);
            File.SetLastWriteTime(dest, entry.GetTimestamp());
        }

        protected abstract void Unpack(ArchiveEntry entry, Stream output, Action<long> progress);
    }

    // Clean-room reader for InstallShield 3 _SETUP.1, based on community
    // format specifications. See THIRD_PARTY_NOTICES.md for references.
    internal sealed class Is3Archive : GameArchive
    {
        public Is3Archive(Stream input) : base(input)
        {
            using (var reader = new BinaryReader(input, Encoding.ASCII, true))
            {
                if (reader.ReadUInt32() != 0x8c655d13u)
                    throw new InvalidDataException("不是有效的 InstallShield 3 压缩包。");
                input.Position = 12;
                int numFiles = reader.ReadUInt16();
                input.Position = 0x33;
                long offset = reader.ReadUInt32();
                Encoding gbk = Encoding.GetEncoding(936);
                for (int i = 0; i < numFiles; i++)
                {
                    input.Position = offset;
                    reader.ReadByte(); // volume
                    ushort directory = reader.ReadUInt16();
                    var entry = new ArchiveEntry
                    {
                        UncompressedSize = reader.ReadUInt32(),
                        CompressedSize = reader.ReadUInt32(),
                        DataOffset = reader.ReadUInt32(),
                        DosDate = reader.ReadUInt16(),
                        DosTime = reader.ReadUInt16()
                    };
                    reader.ReadUInt32(); // attributes
                    int entrySize = reader.ReadUInt16();
                    reader.ReadUInt32(); // flags
                    int nameLength = reader.ReadByte();
                    if (directory != 0 || entrySize < 30 + nameLength || offset + entrySize > input.Length)
                        throw new InvalidDataException("InstallShield 3 文件表无效。");
                    entry.Name = gbk.GetString(reader.ReadBytes(nameLength));
                    offset += entrySize;
                    // This is the original installer registration helper, not a game file.
                    if (!entry.Name.Equals("_ISREG32B.DLL", StringComparison.OrdinalIgnoreCase))
                        AddFile(entry);
                }
            }
        }

        protected override void Unpack(ArchiveEntry entry, Stream output, Action<long> progress)
        {
            PkwareDcl.ExplodeStream(Source, (int)entry.CompressedSize, output, entry.UncompressedSize, progress);
        }
    }

    public sealed class InstallRequest
    {
        public string TargetDir, DiscSource;
        public IDictionary<string, string> Settings;
        public bool TranscodeCinepak, InstallPatch, AutoBackup;
        public bool CreateShortcuts;
    }

    public sealed class InstallResult
    {
        public int ExtractedMainFiles;
        public int TotalCdDataFiles;
        public int CopiedCdBgmFiles;
        public AviStatus Videos;
        public int CreatedShortcutCount;
        public List<string> Warnings = new List<string>();
    }

    public sealed class InstallState
    {
        public string TargetDir;
        public bool DirectoryExists;
        public bool HasLord2Exe;
        public string ResourceDir;
        public string ResourceError;
        internal PatchConfig Config = new PatchConfig();
        public AviStatus ResourceAvis = new AviStatus();
        public List<string> CdDataBgmNames = new List<string>();
        public int CdDataBgmCount { get { return CdDataBgmNames.Count; } }
        public int OrigAviBackupCount;
        public bool HasPatchIni;
        public bool IsPatched;
        public bool IsInstalled;
    }

    public sealed class BgmDeployResult
    {
        public bool Track2Ready;
        public bool Track3Ready;
        public int DeployedCount;
        public int SkippedCount;
        public List<string> Warnings = new List<string>();
        public int ReadyCount { get { return DeployedCount + SkippedCount; } }
    }

    public static class BgmTools
    {
        private static readonly string[] Tracks = { GameResources.Track2Name, GameResources.Track3Name };

        internal static bool ValidTrack(string path)
        {
            string error;
            return SupportedGame.ValidateWavFile(path, out error);
        }

        private static void ProbeTracks(string folder, DiscSession disc, string destination,
            BgmDeployResult result, Action<string> log, bool bundledFlac = false)
        {
            if (disc == null && !Directory.Exists(folder)) return;
            foreach (string name in Tracks)
            {
                bool first = name == GameResources.Track2Name;
                if (first ? result.Track2Ready : result.Track3Ready) continue;
                string source = Path.Combine(folder, name);
                string output = Path.Combine(destination, name);
                if (disc != null)
                {
                    if (!disc.Contains(source)) continue;
                    using (var input = disc.OpenFile(source))
                    using (var file = new FileStream(output, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                        input.CopyTo(file);
                    if (!ValidTrack(output))
                    {
                        File.Delete(output);
                        result.Warnings.Add("已跳过无效的光盘音轨：" + source);
                        continue;
                    }
                }
                else if (bundledFlac)
                {
                    source = Path.ChangeExtension(source, ".flac");
                    if (!File.Exists(source)) continue;
                    if (log != null) log("正在还原无损音轨：" + name);
                    string error;
                    if (!Ffmpeg.DecodeTrack(source, output, out error))
                        throw new InvalidDataException("无法还原音轨 " + name + "：" + error);
                }
                else
                {
                    if (!ValidTrack(source)) continue;
                    File.Copy(source, output);
                    DiscConstants.ClearReadOnly(output);
                }
                if (first) result.Track2Ready = true;
                else result.Track3Ready = true;
                result.DeployedCount++;
                if (log != null) log("已部署 CD-DA 音轨：" + name + " <- " + source);
            }
        }

        private static void ProbeDisc(DiscSession disc, string destination, BgmDeployResult result, Action<string> log)
        {
            ProbeTracks("CDDA", disc, destination, result, log);
            if (result.ReadyCount < 2) ProbeTracks("", disc, destination, result, log);
        }

        // targetDir is the private stage. Existing valid tracks in the real game
        // directory need no staging or rewriting when applying a patch.
        public static BgmDeployResult EnsureBgmTracksDeployed(
            string targetDir, string discSource, string exeDir, Action<string> log,
            string installedDir = null, DiscSession installDisc = null)
        {
            var result = new BgmDeployResult();
            string destination = Path.Combine(targetDir, "cd_data");
            Directory.CreateDirectory(destination);
            if (!string.IsNullOrEmpty(installedDir))
            {
                string existing = Path.Combine(installedDir, "cd_data");
                result.Track2Ready = ValidTrack(Path.Combine(existing, GameResources.Track2Name));
                result.Track3Ready = ValidTrack(Path.Combine(existing, GameResources.Track3Name));
                result.SkippedCount = (result.Track2Ready ? 1 : 0) + (result.Track3Ready ? 1 : 0);
                if (result.ReadyCount == 2)
                {
                    if (log != null) log("已保留现有 CD-DA 双音轨。");
                    return result;
                }
            }

            if (installDisc != null) ProbeDisc(installDisc, destination, result, log);
            // Audio is required even when the user skips cutscene conversion.
            ProbeTracks(Path.Combine(exeDir, "bgm"), null, destination, result, log, bundledFlac: true);
            string external = Environment.GetEnvironmentVariable("LORD2_BGM_DIR");
            if (result.ReadyCount < 2 && !string.IsNullOrWhiteSpace(external))
            {
                ProbeTracks(external, null, destination, result, log);
                if (result.ReadyCount < 2) ProbeTracks(Path.Combine(external, "CDDA"), null, destination, result, log);
            }

            if (result.ReadyCount == 2) return result;
            if (string.IsNullOrEmpty(discSource)) discSource = DiscSession.AutoDetectDiscSource(exeDir);
            if (DiscSession.IsIsoFile(discSource))
            {
                string folder = Path.GetDirectoryName(Path.GetFullPath(discSource));
                ProbeTracks(Path.Combine(folder, "CDDA"), null, destination, result, log);
                if (result.ReadyCount < 2) ProbeTracks(folder, null, destination, result, log);
                if (result.ReadyCount < 2 && installDisc == null)
                {
                    try
                    {
                        using (var disc = DiscSession.Open(discSource))
                            ProbeDisc(disc, destination, result, log);
                    }
                    catch (InvalidDataException ex) { result.Warnings.Add("读取 ISO 音轨失败：" + ex.Message); }
                }
            }

            if (result.ReadyCount < 2)
            {
                string missing = result.Track2Ready ? "Track 3" : result.Track3Ready ? "Track 2" : "Track 2 与 Track 3";
                string warning = "未找到 CD-DA 音轨 " + missing + "，请确认安装包中的 bgm 目录完整，或选择带音轨的 ISO 镜像。";
                result.Warnings.Add(warning);
                if (log != null) log("提示：" + warning);
            }
            return result;
        }
    }

    internal sealed class VideoJob
    {
        public string Name, Path, Codec;
        public double Duration, Weight;
    }

    public sealed class AviStatus
    {
        internal readonly List<VideoJob> Pending = new List<VideoJob>();
        internal int CinepakCount;
        private int Expected { get { return SupportedGame.CdDataAviFiles.Length; } }
        public bool AllCinepakReady { get { return CinepakCount == Expected; } }

        public string Summary
        {
            get
            {
                if (AllCinepakReady) return CinepakCount + "/" + Expected + " Cinepak";
                int iv50 = Pending.Count(job => job.Codec == "IV50");
                if (iv50 == Expected) return iv50 + "/" + Expected + " 待转码 IV50";
                int missing = Expected - CinepakCount - Pending.Count;
                if (missing == Expected) return "缺失 " + missing + " 个 AVI";

                var parts = new List<string>();
                if (CinepakCount > 0) parts.Add(CinepakCount + " Cinepak");
                if (iv50 > 0) parts.Add(iv50 + " IV50");
                if (Pending.Count > iv50) parts.Add((Pending.Count - iv50) + " 其他");
                if (missing > 0) parts.Add("缺失 " + missing);
                return string.Join(" · ", parts);
            }
        }
    }

    public static class AviTools
    {
        public static string InspectAviFourCc(string path)
        {
            double ignoredDuration;
            return InspectAviHeader(path, out ignoredDuration);
        }

        private static string InspectAviHeader(string path, out double durationSeconds)
        {
            durationSeconds = 0.0;
            if (string.IsNullOrEmpty(path) || !File.Exists(path)) return "MISSING";
            try
            {
                using (FileStream fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                using (BinaryReader br = new BinaryReader(fs))
                {
                    long len = fs.Length;
                    if (len < 12) return "UNKNOWN";
                    string riff = ReadTag(br);
                    uint riffSize = br.ReadUInt32();
                    string form = ReadTag(br);
                    if (riff != "RIFF" || form != "AVI ") return "UNKNOWN";
                    long riffEnd = Math.Min(len, 8L + riffSize);
                    string fccHandler = string.Empty;
                    string biCompression = string.Empty;
                    WalkAviList(br, 12L, riffEnd, form, ref fccHandler, ref biCompression, ref durationSeconds);
                    if (fccHandler.Length != 0) return fccHandler.ToUpperInvariant();
                    if (biCompression.Length != 0) return biCompression.ToUpperInvariant();
                    return "UNKNOWN";
                }
            }
            catch
            {
                return "UNKNOWN";
            }
        }

        private static void WalkAviList(
            BinaryReader br,
            long start,
            long end,
            string parent,
            ref string fccHandler,
            ref string biCompression,
            ref double durationSeconds)
        {
            long pos = start;
            bool isVideoStream = false;
            while (pos + 8 <= end)
            {
                br.BaseStream.Position = pos;
                string tag = ReadTag(br);
                uint size = br.ReadUInt32();
                long payloadStart = pos + 8;
                long payloadEnd = payloadStart + size;
                if (payloadEnd > end) payloadEnd = end;
                long nextPos = payloadStart + ((size + 1L) & ~1L);
                if (nextPos <= pos) break;

                if (tag == "LIST" && payloadStart + 4 <= payloadEnd)
                {
                    // Only descend through AVI / hdrl / strl, never into video data.
                    string listType = ReadTag(br);
                    if ((parent == "AVI " && listType == "hdrl") || (parent == "hdrl" && listType == "strl"))
                        WalkAviList(br, payloadStart + 4, payloadEnd, listType, ref fccHandler, ref biCompression, ref durationSeconds);
                }
                else if (parent == "hdrl" && tag == "avih" && payloadStart + 20 <= payloadEnd)
                {
                    uint microSecPerFrame = br.ReadUInt32();
                    br.ReadUInt32(); // maxBytesPerSec
                    br.ReadUInt32(); // paddingGranularity
                    br.ReadUInt32(); // flags
                    uint totalFrames = br.ReadUInt32();
                    if (microSecPerFrame > 0 && totalFrames > 0)
                    {
                        durationSeconds = ((double)microSecPerFrame * (double)totalFrames) / 1000000.0;
                    }
                }
                else if (parent == "strl" && tag == "strh" && payloadStart + 8 <= payloadEnd)
                {
                    isVideoStream = ReadTag(br) == "vids";
                    string handler = ReadTag(br);
                    if (isVideoStream && fccHandler.Length == 0 && IsPrintableFourCc(handler))
                        fccHandler = handler;
                }
                else if (isVideoStream && tag == "strf" && biCompression.Length == 0 && payloadStart + 20 <= payloadEnd)
                {
                    br.BaseStream.Position = payloadStart + 16;
                    string codec = ReadTag(br);
                    if (IsPrintableFourCc(codec)) biCompression = codec;
                }

                if (fccHandler.Length != 0 && durationSeconds > 0.0) return;
                pos = nextPos;
            }
        }

        private static string ReadTag(BinaryReader br)
        {
            byte[] b = br.ReadBytes(4);
            if (b.Length < 4) return string.Empty;
            return Encoding.ASCII.GetString(b);
        }

        private static bool IsPrintableFourCc(string tag)
        {
            if (tag.Length != 4 || tag[0] == ' ' || tag[3] == ' ') return false;
            for (int i = 0; i < 4; i++)
            {
                char c = tag[i];
                if (c < 0x20 || c > 0x7e) return false;
            }
            return true;
        }

        public static AviStatus GetAviStats(string directory)
        {
            var status = new AviStatus();
            foreach (string name in SupportedGame.CdDataAviFiles)
            {
                string path = DiscConstants.FindCaseInsensitiveFile(directory, name);
                double duration;
                string codec = InspectAviHeader(path, out duration);
                if (codec == "MISSING") continue;
                if (codec == "CVID") status.CinepakCount++;
                else status.Pending.Add(new VideoJob { Name = name, Path = path, Codec = codec, Duration = duration });
            }
            return status;
        }

        // Both ISO installation and patch updates use the files selected by the initial scan.
        internal static AviStatus TranscodeCdDataAvis(AviStatus current, string stage, string targetDir,
            Action<string, double> onProgress, Action<string> warn, Action<string> log = null)
        {
            var plan = current.Pending;
            if (plan.Count == 0) return current;
            if (!File.Exists(Ffmpeg.Executable))
            {
                warn("缺少随包 FFmpeg，已保留原版动画。请从完整安装包运行。");
                return current;
            }
            foreach (var job in plan) job.Weight = Math.Max(1, new FileInfo(job.Path).Length);

            // FileBatch publishes cd_data only. Keep all conversions separate
            // until the entire set succeeds, without duplicating the source AVIs.
            string converted = Path.Combine(stage, "convert");
            FileBatch.CheckPlain(converted);
            Directory.CreateDirectory(converted);

            // Cinepak is single-threaded. Start the longest jobs first, without
            // reserving a range of videos for the worker encoding Name.avi.
            int cores = Environment.ProcessorCount;
            var options = new ParallelOptions { MaxDegreeOfParallelism = cores >= 6 ? 3 : Math.Min(cores, 2) };
            var queue = Partitioner.Create(Enumerable.Range(0, plan.Count).OrderByDescending(i => plan[i].Weight),
                EnumerablePartitionerOptions.NoBuffering);
            double totalWeight = plan.Sum(job => job.Weight);
            var progress = new double[plan.Count];
            var failures = new string[plan.Count];
            Parallel.ForEach(queue, options, i =>
            {
                VideoJob job = plan[i];
                string output = Path.Combine(converted, job.Name);
                int lastPercent = -1;
                string error;
                bool ok = Ffmpeg.TranscodeAvi(job.Path, output, job.Duration, ratio =>
                    {
                        lock (progress)
                        {
                            int percent = (int)Math.Round(ratio * 100);
                            if (percent <= lastPercent) return;
                            lastPercent = percent;
                            progress[i] = job.Weight * ratio;
                            onProgress(string.Format("正在转码过场动画 · {0} {1}%", job.Name, percent),
                                progress.Sum() / totalWeight);
                        }
                    }, out error);
                if (!ok) failures[i] = error ?? "转码失败";
            });

            if (failures.Any(message => message != null))
            {
                for (int i = 0; i < plan.Count; i++)
                    if (failures[i] != null) warn("转码 " + plan[i].Name + " 失败：" + failures[i]);
                warn("已保留全部现有过场动画。");
                return current;
            }

            string stagedCd = Path.Combine(stage, "cd_data");
            Directory.CreateDirectory(stagedCd);
            foreach (VideoJob job in plan)
            {
                if (PatchBackup.BackupOriginalAviIfMissing(targetDir, job.Name, job.Path) && log != null)
                    log("已备份原版 AVI：" + job.Name);
                // Only an ISO install already has the original file in the staging area.
                string output = Path.Combine(stagedCd, job.Name);
                if (File.Exists(output))
                {
                    DiscConstants.ClearReadOnly(output);
                    File.Delete(output);
                }
                File.Move(Path.Combine(converted, job.Name), output);
                if (log != null) log(job.Name + ": " + job.Codec + " -> CVID");
            }
            onProgress("过场动画转码完成。", 1.0);
            return new AviStatus { CinepakCount = current.CinepakCount + plan.Count };
        }
    }

    internal static class Ffmpeg
    {
        internal const string X64Tool = @"tools\ffmpeg.exe";
        internal const string Arm64Tool = @"tools\ffmpeg-arm64.exe";
        internal static readonly string Executable = ResolveTool();

        [DllImport("kernel32.dll")]
        private static extern bool IsWow64Process2(IntPtr process, out ushort processMachine, out ushort nativeMachine);

        private static string ResolveTool()
        {
            // The launcher itself is x86 on both platforms.
            const ushort Arm64 = 0xaa64;
            string native = Path.Combine(PatchOps.LauncherDir, Arm64Tool);
            if (File.Exists(native))
            {
                ushort processMachine, nativeMachine;
                try
                {
                    if (IsWow64Process2(new IntPtr(-1), out processMachine, out nativeMachine) && nativeMachine == Arm64)
                        return native;
                }
                catch (EntryPointNotFoundException) { } // Windows predating ARM64
            }
            return Path.Combine(PatchOps.LauncherDir, X64Tool);
        }

        internal static bool DecodeTrack(string source, string output, out string error)
        {
            // Do not resample or remix. Suppress WAV metadata for the original PCM layout.
            const string options = "-map 0:a:0 -map_metadata -1 -c:a pcm_s16le -fflags +bitexact -f wav";
            return Run(source, output, "-xerror -f flac", options, 0, null, out error) &&
                   SupportedGame.ValidateWavFile(output, out error);
        }

        internal static bool TranscodeAvi(string source, string output, double duration,
            Action<double> progress, out string error)
        {
            const string options = "-c:v cinepak -qscale:v 2 -c:a copy -f avi";
            if (!Run(source, output, "", options, duration, progress, out error)) return false;
            string codec = AviTools.InspectAviFourCc(output);
            if (string.Equals(codec, "CVID", StringComparison.OrdinalIgnoreCase)) return true;
            error = "输出视频编码校验失败（实际为 " + codec + "，预期 CVID）。";
            return false;
        }

        private static bool Run(
            string srcPath,
            string outputPath,
            string inputOptions,
            string options,
            double durationSec,
            Action<double> onFileProgress,
            out string error)
        {
            error = string.Empty;
            try
            {
                if (onFileProgress != null) onFileProgress(0.0);

                ProcessStartInfo psi = new ProcessStartInfo();
                psi.FileName = Executable;
                psi.Arguments = "-n -nostdin -loglevel error -progress pipe:1 " + inputOptions + " -i \"" + srcPath +
                    "\" " + options + " \"" + outputPath + "\"";
                psi.UseShellExecute = false;
                psi.CreateNoWindow = true;
                psi.RedirectStandardOutput = true;
                psi.RedirectStandardError = true;
                psi.StandardOutputEncoding = Encoding.UTF8;
                psi.StandardErrorEncoding = Encoding.UTF8;

                StringBuilder errBuf = new StringBuilder();
                const long MaxHardMs = 1800000L;  // 30 min per-file cap
                const long MaxStallMs = 300000L;  // 5 min no-progress stall cap
                Stopwatch sw = Stopwatch.StartNew();
                long lastProgressMs = 0;
                long lastMicroSec = -1;
                long lastFrame = -1;

                using (Process p = new Process())
                {
                    p.StartInfo = psi;
                    p.OutputDataReceived += delegate(object s, DataReceivedEventArgs e)
                    {
                        if (string.IsNullOrEmpty(e.Data)) return;
                        string line = e.Data.Trim();
                        if (line.StartsWith("out_time_ms=", StringComparison.Ordinal) ||
                            line.StartsWith("out_time_us=", StringComparison.Ordinal))
                        {
                            long microSec;
                            if (long.TryParse(line.Substring(line.IndexOf('=') + 1), out microSec) && microSec >= 0)
                            {
                                long prev = Interlocked.Read(ref lastMicroSec);
                                if (microSec > prev)
                                {
                                    Interlocked.Exchange(ref lastMicroSec, microSec);
                                    Interlocked.Exchange(ref lastProgressMs, sw.ElapsedMilliseconds);
                                }
                                if (durationSec > 0.0 && onFileProgress != null)
                                {
                                    double ratio = ((double)microSec / 1000000.0) / durationSec;
                                    if (ratio > 0.99) ratio = 0.99;
                                    onFileProgress(ratio);
                                }
                            }
                        }
                        else if (line.StartsWith("frame=", StringComparison.Ordinal))
                        {
                            long frame;
                            if (long.TryParse(line.Substring(6), out frame) && frame > Interlocked.Read(ref lastFrame))
                            {
                                Interlocked.Exchange(ref lastFrame, frame);
                                Interlocked.Exchange(ref lastProgressMs, sw.ElapsedMilliseconds);
                            }
                        }
                        else if (line == "progress=end")
                        {
                            Interlocked.Exchange(ref lastProgressMs, sw.ElapsedMilliseconds);
                            if (onFileProgress != null) onFileProgress(1.0);
                        }
                    };
                    p.ErrorDataReceived += delegate(object s, DataReceivedEventArgs e)
                    {
                        if (e.Data != null) errBuf.AppendLine(e.Data);
                    };
                    p.Start();
                    p.BeginOutputReadLine();
                    p.BeginErrorReadLine();
                    while (!p.WaitForExit(1000))
                    {
                        long nowMs = sw.ElapsedMilliseconds;
                        long idleMs = nowMs - Interlocked.Read(ref lastProgressMs);
                        if (nowMs < MaxHardMs && idleMs < MaxStallMs) continue;
                        try { p.Kill(); p.WaitForExit(5000); }
                        catch (InvalidOperationException) { }
                        error = nowMs >= MaxHardMs ? "ffmpeg 转码超过 30 分钟上限。" : "ffmpeg 转码超过 5 分钟无进度。";
                        return false;
                    }
                    p.WaitForExit();
                    if (p.ExitCode != 0 || !File.Exists(outputPath) || new FileInfo(outputPath).Length == 0)
                    {
                        error = "exit=" + p.ExitCode + " " + errBuf.ToString().Trim();
                        return false;
                    }
                }

                if (onFileProgress != null) onFileProgress(1.0);
                return true;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                return false;
            }
        }
    }

    public static class DiscInstaller
    {
        public static bool IsValidDiscRoot(string rootDir)
        {
            if (string.IsNullOrEmpty(rootDir) || !Directory.Exists(rootDir)) return false;
            return (File.Exists(Path.Combine(rootDir, DiscSession.Is3Path)) || File.Exists(Path.Combine(rootDir, DiscSession.Is5Path)))
                && File.Exists(Path.Combine(rootDir, "GROUND.RES")) && File.Exists(Path.Combine(rootDir, "0.msn"));
        }

        internal static InstallResult InstallFromDisc(DiscSession disc, InstallRequest req, Action<string, double> onProgress)
        {
            string targetDir = req.TargetDir;
            if (File.Exists(Path.Combine(targetDir, "Lord2.exe")))
                SupportedGame.RequireExecutable(targetDir);
            InstallResult result;
            using (var batch = new FileBatch(targetDir))
            {
                string patchDir = PatchOps.ResolvePatchSourceDir(PatchOps.LauncherDir);
                onProgress("正在复制启动器、补丁和转码工具...", 0.02);
                PatchOps.StageLocalSuite(batch.Stage, targetDir, patchDir, DiscConstants.RequiredDiskBytes);
                result = ExtractInto(disc, req, batch.Stage, onProgress);
                SupportedGame.RequireExecutable(batch.Stage);
                var problems = new List<string>();
                if (SupportedGame.CheckInstallData(batch.Stage, Path.Combine(batch.Stage, "cd_data"), problems.Add) != 0)
                    throw new InvalidDataException(string.Join(Environment.NewLine, problems));
                if (req.TranscodeCinepak)
                    result.Videos = AviTools.TranscodeCdDataAvis(result.Videos, batch.Stage, targetDir,
                        (message, ratio) => onProgress(message, 0.37 + 0.61 * ratio), result.Warnings.Add);

                if (File.Exists(Path.Combine(targetDir, "MYGAME.INI")) && File.Exists(Path.Combine(batch.Stage, "MYGAME.INI")))
                {
                    File.Delete(Path.Combine(batch.Stage, "MYGAME.INI"));
                    result.Warnings.Add("已保留现有的 MYGAME.INI。");
                }
                onProgress("校验通过，正在写入安装目录...", 0.99);
                batch.Commit();
            }
            if (req.CreateShortcuts)
            {
                onProgress("正在创建快捷方式...", 0.995);
                CreateShortcut(DiscConstants.GetStartMenuShortcutPath, targetDir, result);
                CreateShortcut(DiscConstants.GetDesktopShortcutPath, targetDir, result);
            }
            onProgress("安装与复制完成。", 1.0);
            return result;
        }

        private static InstallResult ExtractInto(DiscSession disc, InstallRequest req, string targetDir,
            Action<string, double> onProgress)
        {
            var result = new InstallResult();
            bool is3 = disc.Contains(DiscSession.Is3Path);
            using (Stream source = disc.OpenFile(is3 ? DiscSession.Is3Path : DiscSession.Is5Path))
            {
                GameArchive archive = is3 ? (GameArchive)new Is3Archive(source) : new Is5Archive(source);
                long total = archive.Files.Sum(file => (long)file.UncompressedSize) +
                    SupportedGame.DiscFiles.Sum(name => disc.GetLength(name));
                long done = 0;
                Action<string, long> report = (message, bytes) =>
                {
                    done += bytes;
                    onProgress(message, 0.02 + (double)done / total * (req.TranscodeCinepak ? 0.35 : 0.95));
                };

                foreach (var entry in archive.Files)
                {
                    string message = "正在解压单机文件：" + entry.Name;
                    archive.ExtractFile(entry, targetDir, bytes => report(message, bytes));
                    result.ExtractedMainFiles++;
                }

                string cd = Path.Combine(targetDir, "cd_data");
                Directory.CreateDirectory(cd);
                byte[] buffer = new byte[1024 * 1024];
                foreach (string name in SupportedGame.DiscFiles)
                {
                    string message = "正在复制光盘文件：cd_data\\" + name;
                    using (Stream file = disc.OpenFile(name))
                    using (var output = new FileStream(Path.Combine(cd, name), FileMode.CreateNew, FileAccess.Write, FileShare.None))
                    {
                        int read;
                        while ((read = file.Read(buffer, 0, buffer.Length)) > 0)
                        {
                            output.Write(buffer, 0, read);
                            report(message, read);
                        }
                    }
                    result.TotalCdDataFiles++;
                }

                result.Videos = AviTools.GetAviStats(cd);
                var tracks = BgmTools.EnsureBgmTracksDeployed(targetDir, disc.SourcePath,
                    PatchOps.LauncherDir, message => report(message, 0), installDisc: disc);
                result.CopiedCdBgmFiles = tracks.ReadyCount;
                result.Warnings.AddRange(tracks.Warnings);
            }
            return result;
        }

        private static void CreateShortcut(Func<string> getPath, string targetDir, InstallResult result)
        {
            try
            {
                DiscConstants.CreateShortcut(getPath(), targetDir);
                result.CreatedShortcutCount++;
            }
            catch (Exception ex) { result.Warnings.Add("游戏已安装，创建快捷方式失败：" + ex.Message); }
        }

        public static InstallState DetectInstallState(string targetDir)
        {
            var state = new InstallState { TargetDir = string.Empty };
            if (string.IsNullOrWhiteSpace(targetDir)) return state;
            string full = Path.GetFullPath(targetDir.Trim());
            state.TargetDir = full;
            state.DirectoryExists = Directory.Exists(full);
            if (!state.DirectoryExists) return state;

            state.HasLord2Exe = File.Exists(Path.Combine(full, "Lord2.exe"));
            state.IsInstalled = state.HasLord2Exe && SupportedGame.CoreResFiles.All(name => File.Exists(Path.Combine(full, name)));

            string ini = Path.Combine(full, "lord2patch.ini");
            state.HasPatchIni = File.Exists(ini);
            state.IsPatched = state.HasPatchIni && File.Exists(Path.Combine(full, "ddraw.dll")) &&
                File.Exists(Path.Combine(full, "DdrawProxyImpl.dll"));
            state.OrigAviBackupCount = PatchBackup.GetOriginalAviBackupCount(full);

            // Use one configuration for the UI, resource paths and saves.
            // A failed resource lookup must not discard a readable INI.
            state.Config = null;
            try
            {
                var cfg = state.Config = PatchConfig.Load(ini);
                state.ResourceDir = GameResources.ResolveCdDir(full, cfg);
                if (cfg.FixCdPath)
                    GameResources.NativeCdPrefix(full, state.ResourceDir, msg => state.ResourceError = msg);
                state.ResourceAvis = AviTools.GetAviStats(state.ResourceDir);
                foreach (string track in GameResources.FindBgmFiles(cfg, full, state.ResourceDir, null))
                {
                    if (!track.EndsWith(".wav", StringComparison.OrdinalIgnoreCase) || BgmTools.ValidTrack(track))
                        state.CdDataBgmNames.Add(Path.GetFileName(track));
                }
            }
            catch (IOException ex) { state.ResourceError = ex.Message; }
            catch (UnauthorizedAccessException ex) { state.ResourceError = ex.Message; }
            catch (ArgumentException ex) { state.ResourceError = ex.Message; }
            catch (NotSupportedException ex) { state.ResourceError = ex.Message; }
            return state;
        }
    }
}
