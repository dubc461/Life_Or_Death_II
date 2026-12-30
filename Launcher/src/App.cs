using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using System.Windows;
using Lord2Shared;
using PatchConfig = Lord2Patch.PatchConfig;

namespace Lord2Dist
{
    internal sealed class SaveFileEntry
    {
        public string FullPath;
        public string DisplayName;
        public bool IsIsolated;
        public bool IsValid;
        public int MissionIndex = -1; // 0..17
        public int Money = -1;
        public int ElapsedMs = -1;
        public DateTime LastWriteTime;

        public string ToDisplayLabel()
        {
            string tag = IsIsolated ? "[隔离] " : "[槽位] ";
            string fn = string.IsNullOrEmpty(DisplayName) ? Path.GetFileName(FullPath) : DisplayName;
            if (!IsValid) return tag + fn + " (格式异常)";
            string mStr = (MissionIndex >= 0 && MissionIndex <= 17) ? ("第" + (MissionIndex + 1) + "关") : ("M" + MissionIndex);
            string tStr = "";
            if (ElapsedMs >= 0)
            {
                int sec = ElapsedMs / 1000;
                int h = sec / 3600;
                int m = (sec % 3600) / 60;
                int s = sec % 60;
                tStr = h > 0 ? string.Format(" · {0}:{1:D2}:{2:D2}", h, m, s) : string.Format(" · {0:D2}:{1:D2}", m, s);
            }
            string moneyStr = Money >= 0 ? (" · 资金" + Money) : "";
            return string.Format("{0}{1} · {2}{3}{4} · {5:MM-dd HH:mm}", tag, fn, mStr, moneyStr, tStr, LastWriteTime);
        }
    }

    internal static class SaveVault
    {
        public static string GetIsolatedSaveDir(string gameDir, PatchConfig cfg)
        {
            return Path.Combine(gameDir, cfg == null ? PatchConfig.DefaultSaveDir : cfg.SaveDirectory());
        }

        public static string EnsureIsolatedSaveDir(string gameDir, PatchConfig cfg)
        {
            string dir = GetIsolatedSaveDir(gameDir, cfg);
            Directory.CreateDirectory(dir);
            return dir;
        }

        public static SaveFileEntry Inspect(string fullPath, bool isIsolated)
        {
            var fi = new FileInfo(fullPath);
            var e = new SaveFileEntry
            {
                FullPath = fullPath,
                DisplayName = fi.Name,
                IsIsolated = isIsolated,
                LastWriteTime = fi.Exists ? fi.LastWriteTime : DateTime.MinValue
            };
            if (!fi.Exists) return e;
            try
            {
                var info = SaveCompatibility.Inspect(fullPath);
                int fromName = SaveCompatibility.MissionFromName(fullPath);
                e.MissionIndex = fromName >= 0 ? fromName : info.MissionIndex;
                e.Money = info.Money;
                e.ElapsedMs = info.ElapsedMs;
                e.IsValid = true;
                if (info.MissingGridData) e.DisplayName += "（部分蓝图数据可能缺失）";
            }
            catch (IOException) { }
            catch (InvalidDataException) { }
            catch (UnauthorizedAccessException) { }
            return e;
        }

        public static List<SaveFileEntry> ListSaves(string gameDir, PatchConfig cfg)
        {
            var list = new List<SaveFileEntry>();
            if (string.IsNullOrEmpty(gameDir) || !Directory.Exists(gameDir)) return list;

            string isoDir = GetIsolatedSaveDir(gameDir, cfg);
            if (Directory.Exists(isoDir))
            {
                try
                {
                    foreach (string f in Directory.EnumerateFiles(isoDir))
                    {
                        string ext = Path.GetExtension(f);
                        if (string.Equals(ext, ".sav", StringComparison.OrdinalIgnoreCase) ||
                            string.Equals(ext, ".msn", StringComparison.OrdinalIgnoreCase))
                        {
                            list.Add(Inspect(f, true));
                        }
                    }
                }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }

            for (int slot = 0; slot <= 9; slot++)
            {
                string p = Path.Combine(gameDir, slot + ".SAV");
                if (File.Exists(p)) list.Add(Inspect(p, false));
            }

            list.Sort((a, b) =>
            {
                int cmp = b.IsIsolated.CompareTo(a.IsIsolated);
                if (cmp != 0) return cmp;
                cmp = b.LastWriteTime.CompareTo(a.LastWriteTime);
                if (cmp != 0) return cmp;
                return string.Compare(b.DisplayName, a.DisplayName, StringComparison.OrdinalIgnoreCase);
            });
            return list;
        }
    }

    internal sealed class PatchApplyResult
    {
        public string BackupDir;
        public AviStatus AviAfter;
        public BgmDeployResult BgmResult;
        public bool EffectiveSkipAvi;
    }

    internal static class PatchOps
    {
        private static readonly string LauncherPath = Assembly.GetExecutingAssembly().Location;
        internal static readonly string LauncherDir = Path.GetDirectoryName(LauncherPath);

        public static string ResolvePatchSourceDir(string exeDir)
        {
            string dir = Path.Combine(exeDir, "patch");
            if (SupportedGame.CheckPatchFiles(dir, null) != 0)
                throw new InvalidDataException("安装包缺少完整的 patch 目录，请解压完整安装包。");
            return dir;
        }

        // Keep the deployable payload separate from the active DLLs and user
        // configuration. The local launcher must work after the ZIP is removed.
        internal static void StageLocalSuite(string stage, string target, string patchDir, long reserve)
        {
            string localPatch = Path.Combine(target, "patch");
            bool localSource = DiscConstants.PathsEqual(patchDir, localPatch);
            var payload = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            payload.Add(DiscConstants.LauncherExeName, LauncherPath);
            foreach (string name in SupportedGame.PatchFiles)
                payload.Add(Path.Combine("patch", name), Path.Combine(patchDir, name));
            foreach (string relative in new[] { Ffmpeg.X64Tool, Ffmpeg.Arm64Tool, @"tools\ffmpeg.LICENSE.txt", "THIRD_PARTY_NOTICES.md" })
            {
                string file = Path.Combine(LauncherDir, relative);
                if (File.Exists(file)) payload.Add(relative, file);
            }

            long needed = reserve;
            var planned = new List<string>();
            foreach (var entry in payload)
            {
                string src = entry.Value, dst = Path.Combine(target, entry.Key);
                FileBatch.CheckPlain(Path.GetDirectoryName(dst));
                FileBatch.CheckPlain(dst);
                if (DiscConstants.PathsEqual(src, dst)) continue;
                long length = new FileInfo(src).Length;
                // Stage the entire small patch set for validation, but do not
                // duplicate a matching FFmpeg or a running launcher.
                if (Path.GetDirectoryName(entry.Key) != "patch" && File.Exists(dst) && length == new FileInfo(dst).Length &&
                    FileBatch.SameContents(src, dst)) continue;
                if (entry.Key == DiscConstants.LauncherExeName && File.Exists(dst))
                {
                    // A Windows image in use can sometimes be renamed but cannot
                    // be opened for writing. Never rename a running launcher.
                    try { using (File.Open(dst, FileMode.Open, FileAccess.Write, FileShare.Read)) { } }
                    catch (IOException ex) { throw new IOException("请先关闭游戏目录中正在运行的启动器，再重试。", ex); }
                }
                needed += length;
                planned.Add(entry.Key);
            }
            long free = DiscConstants.GetFreeSpaceBytes(target);
            if (free >= 0 && free < needed)
                throw new IOException(string.Format("目标磁盘可用空间不足。需要约 {0:F1} MB，当前可用 {1:F1} MB。",
                    needed / 1048576.0, free / 1048576.0));
            foreach (string relative in planned)
            {
                string dst = Path.Combine(stage, relative);
                Directory.CreateDirectory(Path.GetDirectoryName(dst));
                File.Copy(payload[relative], dst);
            }
            string checkDir = Path.Combine(stage, "patch");
            if (!localSource && SupportedGame.CheckPatchFiles(checkDir, null) != 0)
                throw new InvalidDataException("安装包中的补丁文件不完整或格式错误。");
        }

        public static void SaveLaunchSettings(string targetDir, IDictionary<string, string> iniOverrides)
        {
            if (string.IsNullOrEmpty(targetDir) || iniOverrides == null || iniOverrides.Count == 0) return;
            using (var batch = new FileBatch(targetDir))
            {
                string iniPath = Path.Combine(targetDir, "lord2patch.ini");
                FileBatch.CheckPlain(iniPath);
                bool existed = File.Exists(iniPath);
                string source = existed ? iniPath :
                    Path.Combine(ResolvePatchSourceDir(LauncherDir), "lord2patch.ini");
                string iniText = File.ReadAllText(source, Encoding.UTF8);
                string updated = PatchIni.Update(iniText, iniOverrides);
                if (!existed || !string.Equals(updated, iniText, StringComparison.Ordinal))
                    File.WriteAllText(Path.Combine(batch.Stage, "lord2patch.ini"), updated, new UTF8Encoding(false));
                batch.Commit();
            }
        }

        // Returns null for an installation without active patch files.
        public static PatchApplyResult InstallGame(InstallRequest req, Action<string, double> onProgress, Action<string> log)
        {
            double installPercent = req.InstallPatch ? 90 : 100;
            InstallResult res;
            log("开始从 ISO 镜像安装：" + req.DiscSource + " -> " + req.TargetDir);
            using (DiscSession disc = DiscSession.Open(req.DiscSource))
            {
                res = DiscInstaller.InstallFromDisc(disc, req,
                    (msg, ratio) => onProgress(msg, installPercent * ratio));
                log(string.Format("游戏文件安装完成：主程序 {0} 个，cd_data {1} 个，CD-DA 音轨 {2} 个，AVI 模式={3}，快捷方式 {4} 个。",
                    res.ExtractedMainFiles, res.TotalCdDataFiles, res.CopiedCdBgmFiles, res.Videos.Summary, res.CreatedShortcutCount));
                foreach (string warning in res.Warnings) log("警告：" + warning);
            }

            if (!req.InstallPatch)
            {
                log("已按选择跳过补丁部署和补丁备份。");
                return null;
            }

            // The ISO transaction has already handled video conversion and staged
            // the local suite. A patch failure leaves a usable install for retry.
            try
            {
                log("正在自动应用兼容补丁。");
                return ApplyPatch(req, (msg, pct) => onProgress(msg, installPercent + (100 - installPercent) * pct / 100), log, res);
            }
            catch (Exception ex)
            {
                throw new InvalidOperationException("游戏文件已安装，但自动应用补丁失败。可直接重试应用补丁。\n" + ex.Message, ex);
            }
        }

        private static AviStatus PrepareVideos(string stage, InstallRequest req, PatchConfig config,
            AviStatus installed, Action<string, double> report, Action<string> log)
        {
            string active = GameResources.ResolveCdDir(req.TargetDir, config);
            bool local = DiscConstants.PathsEqual(active, Path.Combine(req.TargetDir, "cd_data"));
            var current = local && installed != null ? installed : AviTools.GetAviStats(active);
            log("当前过场 AVI 状态：" + current.Summary);
            if (installed != null || !req.TranscodeCinepak || current.Pending.Count == 0) return current;
            if (!local)
            {
                log("仅转码安装目录下 cd_data 中的动画，已保留外部资源：" + active);
                return current;
            }

            return AviTools.TranscodeCdDataAvis(current, stage, req.TargetDir,
                (msg, ratio) => report(msg, 18 + ratio * 78), warning => log("警告：" + warning), log);
        }

        public static PatchApplyResult ApplyPatch(InstallRequest req, Action<string, double> report,
            Action<string> log, InstallResult installation = null)
        {
            string targetDir = req.TargetDir;
            SupportedGame.RequireExecutable(targetDir);
            if (SupportedGame.CheckInstallData(targetDir, null, log) != 0)
                throw new InvalidDataException("主程序资源缺失或损坏，请从原盘重新安装。");

            var res = new PatchApplyResult();
            using (var batch = new FileBatch(targetDir))
            {
                // The installed launcher and the portable package share one layout.
                string exeDir = installation == null ? LauncherDir : targetDir;
                string patchDir = ResolvePatchSourceDir(exeDir);
                if (!DiscConstants.PathsEqual(exeDir, targetDir))
                    StageLocalSuite(batch.Stage, targetDir, patchDir, 0);

                if (req.AutoBackup)
                {
                    report("正在备份原文件...", 5);
                    BackupSnapshot snap = PatchBackup.CreateBackup(targetDir);
                    res.BackupDir = snap.Path;
                    log("已创建备份快照：" + snap.Timestamp + " (" + snap.FileCount + " 个记录) -> " + snap.Path);
                }

                report("正在复制兼容补丁文件...", 12);
                foreach (string name in SupportedGame.PatchBinaries)
                    File.Copy(Path.Combine(patchDir, name), Path.Combine(batch.Stage, name));

                string iniPath = Path.Combine(targetDir, "lord2patch.ini");
                FileBatch.CheckPlain(iniPath);
                string iniText = File.ReadAllText(File.Exists(iniPath) ? iniPath : Path.Combine(patchDir, "lord2patch.ini"), Encoding.UTF8);
                report("正在检查双音轨背景音乐...", 14);
                res.BgmResult = BgmTools.EnsureBgmTracksDeployed(batch.Stage, req.DiscSource, exeDir, log, targetDir);
                log(string.Format("CD-DA 背景音乐 {0}/2 首，新增 {1} 首，沿用 {2} 首。",
                    res.BgmResult.ReadyCount, res.BgmResult.DeployedCount, res.BgmResult.SkippedCount));

                var changes = new Dictionary<string, string>(req.Settings, StringComparer.OrdinalIgnoreCase);
                PatchConfig cfg = PatchConfig.Parse(iniText);
                res.AviAfter = PrepareVideos(batch.Stage, req, cfg, installation == null ? null : installation.Videos, report, log);
                if (res.AviAfter.Pending.Count > 0)
                {
                    changes["skip_avi"] = "1";
                    log("检测到非 Cinepak 过场动画，已设置自动跳过。");
                }
                if (changes.Count > 0) iniText = PatchIni.Update(iniText, changes);
                res.EffectiveSkipAvi = PatchConfig.Parse(iniText).SkipAvi;
                log("已保存兼容设置，跳过过场动画=" + (res.EffectiveSkipAvi ? "1" : "0"));
                File.WriteAllText(Path.Combine(batch.Stage, "lord2patch.ini"), iniText, new UTF8Encoding(false));
                if (SupportedGame.CheckPatchFiles(batch.Stage, log) != 0)
                    throw new InvalidDataException("补丁文件不完整或格式错误。");
                batch.Commit();
            }
            report("补丁应用完成", 100);
            return res;
        }

    }

    internal static class Program
    {
        [STAThread]
        private static int Main()
        {
            var app = new Application { ShutdownMode = ShutdownMode.OnMainWindowClose };
            return app.Run(new MainWindow(GameLaunch.DefaultDirectory()));
        }
    }
}
