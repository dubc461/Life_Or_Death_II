using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Lord2Shared;

namespace Lord2Dist
{
    public sealed class BackupSnapshot
    {
        public string Timestamp;
        public string Path;
        public int FileCount;
        internal DateTime CreatedUtc;
    }

    public sealed class RestoreResult
    {
        public int RestoredFiles;
        public int DeletedFiles;
        public int RestoredAvis;
    }

    public static class PatchBackup
    {
        private const string BackupRoot = "patch_backup";
        private const string Manifest = "backup_manifest.txt";
        private const string Originals = "orig_avi";
        private const string VideoManifest = "orig_avi_manifest.txt";
        private const string GameExe = "Lord2.exe";
        private const string StampFormat = "yyyyMMdd_HHmmss";

        // The installer, tools and patch source are independent of the active patch.
        private static readonly string[] Tracked = new[] { GameExe }.Concat(SupportedGame.PatchFiles).ToArray();

        private static string GameDirectory(string targetDir)
        {
            if (string.IsNullOrWhiteSpace(targetDir))
                throw new ArgumentException("目标游戏目录不能为空。", "targetDir");
            string target = Path.GetFullPath(targetDir.Trim());
            FileBatch.CheckPlain(target);
            return target;
        }

        public static BackupSnapshot CreateBackup(string targetDir)
        {
            string target = GameDirectory(targetDir);
            SupportedGame.RequireExecutable(target);
            string root = Path.Combine(target, BackupRoot);
            FileBatch.CheckPlain(root);
            Directory.CreateDirectory(root);

            DateTime now = DateTime.Now;
            string stamp = now.ToString(StampFormat, CultureInfo.InvariantCulture);
            string dir = Path.Combine(root, stamp);
            for (int n = 1; Directory.Exists(dir) || File.Exists(dir); n++)
                dir = Path.Combine(root, stamp + "_" + n.ToString(CultureInfo.InvariantCulture));

            var snapshot = new BackupSnapshot
            {
                Path = dir, Timestamp = Path.GetFileName(dir), CreatedUtc = now.ToUniversalTime()
            };
            var entries = new Dictionary<string, string>
            {
                { "version", "2" },
                { "created_utc", snapshot.CreatedUtc.ToString("O", CultureInfo.InvariantCulture) }
            };

            // Only publish the snapshot after every copy and its manifest are complete.
            string staging = Path.Combine(root, ".snapshot-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(staging);
            try
            {
                foreach (string name in Tracked)
                {
                    string source = Path.Combine(target, name);
                    FileBatch.CheckPlain(source);
                    long size = -1; // Absent at backup time. An empty INI is still a file.
                    if (File.Exists(source))
                    {
                        string copy = Path.Combine(staging, name);
                        File.Copy(source, copy);
                        DiscConstants.ClearReadOnly(copy);
                        size = new FileInfo(copy).Length;
                        snapshot.FileCount++;
                    }
                    else if (name == GameExe || Directory.Exists(source))
                        throw new IOException("无法备份游戏文件：" + name);
                    entries["file." + name + ".size"] = size.ToString(CultureInfo.InvariantCulture);
                }
                entries["file_count"] = snapshot.FileCount.ToString(CultureInfo.InvariantCulture);
                WriteManifest(Path.Combine(staging, Manifest), entries);
                Directory.Move(staging, dir);
                return snapshot;
            }
            catch
            {
                // No recursion into any unexpected files or directories.
                try
                {
                    foreach (string name in Tracked) File.Delete(Path.Combine(staging, name));
                    File.Delete(Path.Combine(staging, Manifest));
                    Directory.Delete(staging, false);
                }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
                throw;
            }
        }

        private static BackupSnapshot ReadSnapshot(string dir, out long[] sizes)
        {
            FileBatch.CheckPlain(dir);
            var entries = ReadManifest(Path.Combine(dir, Manifest), "2");
            DateTime created;
            int count;
            if (!DateTime.TryParseExact(Value(entries, "created_utc"), "O", CultureInfo.InvariantCulture,
                    DateTimeStyles.RoundtripKind, out created) ||
                !int.TryParse(Value(entries, "file_count"), NumberStyles.None, CultureInfo.InvariantCulture, out count))
                throw new InvalidDataException("备份清单不完整。");

            sizes = new long[Tracked.Length];
            int present = 0;
            for (int i = 0; i < Tracked.Length; i++)
            {
                string name = Tracked[i];
                if (!long.TryParse(Value(entries, "file." + name + ".size"), NumberStyles.AllowLeadingSign,
                        CultureInfo.InvariantCulture, out sizes[i]) ||
                    sizes[i] < -1 || (name == GameExe && sizes[i] <= 0))
                    throw new InvalidDataException("备份清单缺失或不一致：" + name);
                if (sizes[i] >= 0) present++;
            }
            if (count != present) throw new InvalidDataException("备份清单文件数不符。");
            return new BackupSnapshot
            {
                Path = dir, Timestamp = Path.GetFileName(dir), CreatedUtc = created, FileCount = count
            };
        }

        public static List<BackupSnapshot> ListBackups(string targetDir)
        {
            var list = new List<BackupSnapshot>();
            if (string.IsNullOrWhiteSpace(targetDir)) return list;
            try
            {
                string root = Path.Combine(GameDirectory(targetDir), BackupRoot);
                if (!Directory.Exists(root)) return list;
                FileBatch.CheckPlain(root);
                foreach (string dir in Directory.EnumerateDirectories(root, "????????_??????*"))
                {
                    try
                    {
                        long[] sizes;
                        list.Add(ReadSnapshot(dir, out sizes));
                    }
                    catch (InvalidDataException) { } // Incomplete or unsupported snapshot.
                    catch (IOException) { }
                    catch (UnauthorizedAccessException) { }
                }
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }

            list.Sort((a, b) =>
            {
                int cmp = b.CreatedUtc.CompareTo(a.CreatedUtc);
                if (cmp != 0) return cmp;
                int first = 0, second = 0;
                if (a.Timestamp.Length > 16) int.TryParse(a.Timestamp.Substring(16), out first);
                if (b.Timestamp.Length > 16) int.TryParse(b.Timestamp.Substring(16), out second);
                return second.CompareTo(first);
            });
            return list;
        }

        public static RestoreResult RestoreBackup(string targetDir, string backupDir)
        {
            string target = GameDirectory(targetDir);
            string root = Path.Combine(target, BackupRoot);
            FileBatch.CheckPlain(root);
            string dir = Path.GetFullPath(backupDir).TrimEnd('\\', '/');
            if (!DiscConstants.PathsEqual(Path.GetDirectoryName(dir), root))
                throw new InvalidDataException("备份快照必须位于此游戏的备份目录中。");
            long[] sizes;
            ReadSnapshot(dir, out sizes);
            var result = new RestoreResult();
            using (var batch = new FileBatch(target))
            {
                for (int i = 0; i < Tracked.Length; i++)
                {
                    string name = Tracked[i];
                    string src = Path.Combine(dir, name);
                    string dst = Path.Combine(target, name);
                    FileBatch.CheckPlain(src);
                    if (sizes[i] < 0)
                    {
                        if (File.Exists(src)) throw new InvalidDataException("备份清单与实际文件不符：" + name);
                        if (File.Exists(dst))
                        {
                            batch.Remove(name);
                            result.DeletedFiles++;
                        }
                        continue;
                    }

                    string staged = Path.Combine(batch.Stage, name);
                    File.Copy(src, staged);
                    if (new FileInfo(staged).Length != sizes[i])
                        throw new InvalidDataException("备份文件大小不符：" + name);
                    result.RestoredFiles++;
                }
                SupportedGame.RequireExecutable(batch.Stage);
                // No patch modifies the original program. Never replace a different
                // game edition with a copied snapshot from another installation.
                string exe = Path.Combine(target, GameExe);
                if (File.Exists(exe))
                {
                    FileBatch.CheckPlain(exe);
                    string staged = Path.Combine(batch.Stage, GameExe);
                    if (!FileBatch.SameContents(exe, staged))
                        throw new InvalidDataException("备份与目标游戏主程序不一致。");
                    File.Delete(staged);
                }
                FinishRestore(batch, target, result);
            }
            return result;
        }

        public static RestoreResult RemovePatchOnly(string targetDir)
        {
            string target = GameDirectory(targetDir);
            SupportedGame.RequireExecutable(target);
            var result = new RestoreResult();
            using (var batch = new FileBatch(target))
            {
                foreach (string name in SupportedGame.PatchFiles)
                {
                    if (!File.Exists(Path.Combine(target, name))) continue;
                    batch.Remove(name);
                    result.DeletedFiles++;
                }
                FinishRestore(batch, target, result);
            }
            return result;
        }

        private static string VideoDirectory(string target)
        {
            string root = Path.Combine(target, BackupRoot);
            string dir = Path.Combine(root, Originals);
            FileBatch.CheckPlain(root);
            FileBatch.CheckPlain(dir);
            return dir;
        }

        private static Dictionary<string, string> ReadVideos(string dir)
        {
            string path = Path.Combine(dir, VideoManifest);
            if (!File.Exists(path)) return new Dictionary<string, string> { { "version", "1" } };
            return ReadManifest(path, "1");
        }

        public static bool BackupOriginalAviIfMissing(string targetDir, string name, string srcPath)
        {
            FileBatch.CheckLeaf(name);
            string codec = AviTools.InspectAviFourCc(srcPath);
            if (codec == "CVID" || codec == "MISSING") return false;
            if (codec == "UNKNOWN") throw new InvalidDataException("无法识别原始动画：" + name);
            string dir = VideoDirectory(GameDirectory(targetDir));
            var entries = ReadVideos(dir);
            if (CheckedVideo(dir, name, entries) != null) return false;

            // Publish the original and its metadata in one rollback-capable batch.
            using (var batch = new FileBatch(dir))
            {
                string copy = Path.Combine(batch.Stage, name);
                File.Copy(srcPath, copy);
                DiscConstants.ClearReadOnly(copy);
                entries["avi." + name + ".size"] = new FileInfo(copy).Length.ToString(CultureInfo.InvariantCulture);
                entries["avi." + name + ".fourcc"] = codec;
                WriteManifest(Path.Combine(batch.Stage, VideoManifest), entries);
                batch.Commit();
            }
            return true;
        }

        public static int GetOriginalAviBackupCount(string targetDir)
        {
            if (string.IsNullOrWhiteSpace(targetDir)) return 0;
            try
            {
                string dir = VideoDirectory(GameDirectory(targetDir));
                var entries = ReadVideos(dir);
                int count = 0;
                foreach (string name in SupportedGame.CdDataAviFiles)
                    if (entries.ContainsKey("avi." + name + ".size") && File.Exists(Path.Combine(dir, name)))
                        count++;
                return count;
            }
            catch (InvalidDataException) { return 0; }
            catch (IOException) { return 0; }
            catch (UnauthorizedAccessException) { return 0; }
        }

        private static string CheckedVideo(string dir, string name, Dictionary<string, string> entries)
        {
            string path = Path.Combine(dir, name);
            FileBatch.CheckPlain(path);
            string key = "avi." + name;
            string size = Value(entries, key + ".size");
            string codec = Value(entries, key + ".fourcc");
            if (size == null && codec == null && !File.Exists(path)) return null;
            long expected;
            if (!long.TryParse(size, NumberStyles.None, CultureInfo.InvariantCulture, out expected) ||
                !File.Exists(path) || expected != new FileInfo(path).Length ||
                codec == "CVID" || codec == "UNKNOWN" || codec != AviTools.InspectAviFourCc(path))
                throw new InvalidDataException("原版动画备份缺失或格式不符：" + name);
            return path;
        }

        private static void FinishRestore(FileBatch batch, string target, RestoreResult result)
        {
            string dir = VideoDirectory(target);
            var entries = ReadVideos(dir);
            string cd = Path.Combine(batch.Stage, "cd_data");
            foreach (string name in SupportedGame.CdDataAviFiles)
            {
                string source = CheckedVideo(dir, name, entries);
                if (source == null) continue;
                if (result.RestoredAvis == 0) Directory.CreateDirectory(cd);
                File.Copy(source, Path.Combine(cd, name));
                result.RestoredAvis++;
            }
            batch.Commit();
        }

        private static void WriteManifest(string path, Dictionary<string, string> entries)
        {
            using (var writer = new StreamWriter(path, false, new UTF8Encoding(false)))
                foreach (var pair in entries)
                    writer.WriteLine(pair.Key + "=" + pair.Value);
        }

        private static Dictionary<string, string> ReadManifest(string path, string version)
        {
            FileBatch.CheckPlain(path);
            var entries = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (string line in File.ReadLines(path, Encoding.UTF8))
            {
                int eq = line.IndexOf('=');
                if (eq <= 0 || entries.ContainsKey(line.Substring(0, eq)))
                    throw new InvalidDataException("备份清单中有无效或重复的条目。");
                entries.Add(line.Substring(0, eq), line.Substring(eq + 1));
            }
            if (Value(entries, "version") != version)
                throw new InvalidDataException("不支持此备份清单版本。");
            return entries;
        }

        private static string Value(Dictionary<string, string> entries, string key)
        {
            string value;
            return entries.TryGetValue(key, out value) ? value : null;
        }
    }
}
