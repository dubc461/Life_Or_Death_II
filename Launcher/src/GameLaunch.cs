using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;
using Lord2Patch;

namespace Lord2Shared
{
    internal static class GameLaunch
    {
        internal const string LaunchHeader = "=== Lord2Launcher ===";

        public static string DefaultDirectory()
        {
            string local = AppDomain.CurrentDomain.BaseDirectory;
            if (File.Exists(Path.Combine(local, "Lord2.exe"))) return local.TrimEnd('\\');
            string docs = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
            if (string.IsNullOrEmpty(docs)) docs = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            return Path.Combine(docs, "Lord2");
        }

        private const string MutexName = @"Local\Lord2Patch_SingleInstance";
        private const string EnvOverrideMission = "LORD2_OVERRIDE_MISSION";
        private const string EnvOverrideBriefing = "LORD2_OVERRIDE_BRIEFING";
        private const string EnvOverrideLoadSave = "LORD2_OVERRIDE_LOADSAVE";

        public static int Run(string directory, int mission, bool? briefing, string savePath)
        {
            string gameDir = Path.GetFullPath(directory);
            string exePath = Path.Combine(gameDir, "Lord2.exe");
            string iniPath = Path.Combine(gameDir, "lord2patch.ini");
            PatchConfig cfg = PatchConfig.Load(iniPath);
            string logPath = cfg.DebugLog ? Path.Combine(gameDir, cfg.LogFile) : null;
            Action<string> log = msg =>
            {
                if (string.IsNullOrEmpty(logPath)) return;
                string line = string.Format("[{0:yyyy-MM-dd HH:mm:ss}] {1}{2}", DateTime.Now, msg, Environment.NewLine);
                try { File.AppendAllText(logPath, line, Encoding.UTF8); }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            };

            log(LaunchHeader);
            log("GameDir=" + gameDir + " INI=" + iniPath);
            if (!File.Exists(exePath))
            {
                log("ERROR: Lord2.exe not found at " + exePath);
                return 1;
            }
            if (cfg.SingleInstance && GameIsRunning())
            {
                log("Another instance is already running.");
                return 3;
            }
            bool proxy = File.Exists(Path.Combine(gameDir, "ddraw.dll"));
            bool impl = File.Exists(Path.Combine(gameDir, "DdrawProxyImpl.dll"));
            if ((proxy && !impl) || (!proxy && (mission > 0 || savePath != null)))
            {
                log("ERROR: Missing required patch components.");
                return 5;
            }
            if (proxy && cfg.FixCdPath &&
                GameResources.LaunchCdPrefix(gameDir, GameResources.ResolveCdDir(gameDir, cfg), log) == null) return 2;
            var start = new ProcessStartInfo(exePath) { WorkingDirectory = gameDir, UseShellExecute = false };
            SetOverride(start, EnvOverrideMission, mission > 0 ? (mission - 1).ToString(CultureInfo.InvariantCulture) : null, log);
            SetOverride(start, EnvOverrideLoadSave, savePath == null ? null : SaveCompatibility.StageForBoot(gameDir, savePath, log), log);
            SetOverride(start, EnvOverrideBriefing, briefing.HasValue ? (briefing.Value ? "1" : "0") : null, log);

            using (var proc = Process.Start(start))
            {
                if (proc == null) return 5;
                log("Launched Lord2.exe PID=" + proc.Id);
                return 0;
            }
        }

        private static void SetOverride(ProcessStartInfo start, string key, string value, Action<string> log)
        {
            if (value == null) start.EnvironmentVariables.Remove(key);
            else
            {
                start.EnvironmentVariables[key] = value;
                log("Override " + key + "=" + value);
            }
        }

        // The game owns this mutex. Never keep a probe open across Process.Start.
        private static bool GameIsRunning()
        {
            try { using (Mutex.OpenExisting(MutexName)) return true; }
            catch (WaitHandleCannotBeOpenedException) { return false; }
            catch (UnauthorizedAccessException) { return true; }
        }
    }
}
