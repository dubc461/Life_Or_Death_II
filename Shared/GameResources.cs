using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using Lord2Patch;

namespace Lord2Shared
{
    // Locate resources for reading. Installation, transcoding and removal always
    // use the managed cd_data folder, never a user-supplied or mounted directory.
    public static class GameResources
    {
        private static string FolderPath(string directory)
        {
            return Path.GetFullPath(directory).TrimEnd('\\', '/') + "\\";
        }

        private static bool HasDiscMarker(string directory)
        {
            return File.Exists(Path.Combine(directory, "GROUND.RES")) ||
                   File.Exists(Path.Combine(directory, "Name.avi"));
        }

        // Return one absolute path for file access. Convert to the game's ANSI
        // prefix only when passing this directory to the original executable.
        public static string ResolveCdDir(string gameDir, PatchConfig cfg)
        {
            if (cfg != null && !string.IsNullOrWhiteSpace(cfg.CdDir))
                return FolderPath(Path.Combine(gameDir, cfg.CdDir.Trim()));

            string local = Path.Combine(gameDir, "cd_data");
            foreach (string path in new[] { local, gameDir, Path.Combine(gameDir, "cd") })
                if (HasDiscMarker(path)) return FolderPath(path);

            try
            {
                foreach (DriveInfo drive in DriveInfo.GetDrives())
                {
                    try
                    {
                        if (drive.DriveType == DriveType.CDRom && drive.IsReady &&
                            HasDiscMarker(drive.RootDirectory.FullName))
                            return drive.RootDirectory.FullName;
                    }
                    catch (IOException) { } // Disc ejected during detection.
                    catch (UnauthorizedAccessException) { }
                }
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            return FolderPath(local);
        }

        internal static bool IsAscii(string text)
        {
            foreach (char c in text) if (c > 127) return false;
            return true;
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
        private static extern uint GetShortPathNameW(string path, StringBuilder result, uint length);

        internal static string ShortPath(string path)
        {
            var result = new StringBuilder(1024);
            uint n = GetShortPathNameW(path, result, (uint)result.Capacity);
            return n > 0 && n < result.Capacity ? result.ToString() : null;
        }

        private static string UsablePrefix(string root, string directory)
        {
            if (string.IsNullOrEmpty(directory)) return null;
            string path = directory.TrimEnd('\\', '/') + "\\";
            if (!string.IsNullOrEmpty(root) && path.StartsWith(root, StringComparison.OrdinalIgnoreCase))
                path = path.Substring(root.Length);

            // The game root is an empty prefix, not the INI's auto setting.
            // Leave room for "GROUND.RES" and the NUL in the 260-byte path.
            byte[] bytes = Encoding.Default.GetBytes(path);
            if (bytes.Length + "GROUND.RES".Length + 1 > 260 ||
                Encoding.Default.GetString(bytes) != path) return null;
            return path;
        }

        // fullDir is the already selected location. Never search for another
        // disc while translating it for the game's ANSI file APIs.
        public static string NativeCdPrefix(string gameDir, string fullDir, Action<string> log)
        {
            string root = FolderPath(gameDir);
            string prefix = UsablePrefix(root, fullDir);
            if (prefix != null) return prefix;

            string shortRoot = ShortPath(root);
            string shortDir = ShortPath(fullDir);
            if (!string.IsNullOrEmpty(shortDir) && Directory.Exists(shortDir))
            {
                prefix = UsablePrefix(shortRoot == null ? null : shortRoot.TrimEnd('\\') + "\\", shortDir);
                if (prefix != null) return prefix;
            }
            if (log != null)
                log("[FAIL] cd_dir 无法用于原版游戏，请使用较短且系统代码页可表示的目录（如 cd_data）：" + fullDir);
            return null;
        }

        internal static string LaunchCdPrefix(string gameDir, string fullDir, Action<string> log)
        {
            if (!File.Exists(Path.Combine(fullDir, "GROUND.RES")))
            {
                if (log != null) log("[FAIL] cd_dir 缺少 GROUND.RES：" + fullDir);
                return null;
            }
            return NativeCdPrefix(gameDir, fullDir, log);
        }

        public const string Track2Name = "LordII_Track2.wav";
        public const string Track3Name = "LordII_Track3.wav";

        // Return full paths for inspection. The proxy alone converts them for MCI.
        internal static List<string> FindBgmFiles(PatchConfig cfg, string gameDir, string cdDir, Action<string> log)
        {
            var tracks = new List<string>(2);
            if (cfg != null && !string.IsNullOrWhiteSpace(cfg.BgmFile))
            {
                foreach (string part in cfg.BgmFile.Split(';'))
                {
                    string raw = part.Trim();
                    if (raw.Length == 0) continue;
                    string path = Path.Combine(gameDir ?? "", raw);
                    if (File.Exists(path)) tracks.Add(Path.GetFullPath(path));
                    else if (log != null) log("WARN: bgm_file not found (" + path + ")");
                    if (tracks.Count == 2) break;
                }
                return tracks;
            }

            // Preserve per-track search priority when the two WAVs live in
            // different folders. Other filenames must be specified in bgm_file.
            string first = null, second = null;
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string dir in new[] { Path.Combine(gameDir, "cd_data"), Path.Combine(gameDir, "CDDA"),
                                           gameDir, cdDir, Path.Combine(cdDir, "CDDA") })
            {
                string folder = FolderPath(dir);
                if (!seen.Add(folder)) continue;
                if (first == null && File.Exists(folder + Track2Name)) first = folder + Track2Name;
                if (second == null && File.Exists(folder + Track3Name)) second = folder + Track3Name;
                if (first != null && second != null) break;
            }
            if (first != null) tracks.Add(first);
            if (second != null) tracks.Add(second);
            return tracks;
        }
    }
}
