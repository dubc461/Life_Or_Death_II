using System;
using System.IO;
using System.Text;
using PatchConfig = Lord2Patch.PatchConfig;

namespace Lord2Dist
{
    // Setup and patch operations are separate from the game's append-only trace.
    internal sealed class LauncherLogs
    {
        private const string InstallFile = "lord2install.log";
        private const int DisplayBytes = 1024 * 1024;
        private readonly StringBuilder pending = new StringBuilder();
        private readonly string target;

        public LauncherLogs(string directory) { target = directory; }

        public string Record(string message)
        {
            string line = string.Format("[{0:yyyy-MM-dd HH:mm:ss}] {1}{2}", DateTime.Now, message, Environment.NewLine);
            lock (pending) pending.Append(line);
            return line;
        }

        // The destination may not exist until the installer has finished staging.
        // A log write failure must not turn a completed install into a failed one.
        public string Save()
        {
            try
            {
                lock (pending)
                {
                    if (pending.Length == 0) return null;
                    if (!Directory.Exists(target)) return "安装目录尚未创建，日志仅在当前窗口可见。";
                    string path = Path.Combine(target, InstallFile);
                    Lord2Shared.FileBatch.CheckPlain(target);
                    Lord2Shared.FileBatch.CheckPlain(path);
                    File.AppendAllText(path, pending.ToString(), Encoding.UTF8);
                    pending.Clear();
                }
                return null;
            }
            catch (Exception ex)
            {
                if (!IsFileError(ex)) throw;
                return "无法保存安装日志：" + ex.Message;
            }
        }

        private static bool IsFileError(Exception ex)
        {
            return ex is IOException || ex is UnauthorizedAccessException || ex is ArgumentException ||
                   ex is NotSupportedException || ex is System.Security.SecurityException;
        }

        public static string Read(string directory, bool runtime)
        {
            if (string.IsNullOrEmpty(directory) || !Directory.Exists(directory)) return "";
            try
            {
                string file = InstallFile;
                if (runtime)
                {
                    PatchConfig cfg = PatchConfig.Load(Path.Combine(directory, "lord2patch.ini"));
                    if (!cfg.DebugLog) return "已在 lord2patch.ini 中关闭运行日志。";
                    file = cfg.LogFile;
                }

                string path = Path.Combine(directory, file);
                using (var input = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                {
                    // Snapshot the end once. The game can keep appending while we read.
                    long length = input.Length;
                    int count = (int)Math.Min(length, DisplayBytes);
                    bool truncated = length > count;
                    if (truncated) input.Position = length - count;
                    byte[] bytes;
                    using (var reader = new BinaryReader(input)) bytes = reader.ReadBytes(count);
                    string text = Encoding.UTF8.GetString(bytes).TrimStart('\uFEFF');
                    int start = runtime ? LastRunStart(text) : -1;
                    if (start >= 0) return text.Substring(start);
                    if (!truncated) return text;
                    int next = text.IndexOf('\n') + 1;
                    if (next > 0 && next < text.Length) text = text.Substring(next);
                    return "仅显示末尾 1 MB。" + Environment.NewLine + text;
                }
            }
            catch (FileNotFoundException) { return ""; }
            catch (DirectoryNotFoundException) { return ""; }
            catch (Exception ex)
            {
                if (!IsFileError(ex)) throw;
                return "无法读取日志：" + ex.Message;
            }
        }

        private const string ProxyHeader = "=== DdrawProxyImpl in-process W^X init ===";
        private static readonly string[] RunBoundaries = {
            ProxyHeader, "ERROR: ",
            "Another instance is already running"
        };

        // A normal launch has a launcher header followed by a proxy header.
        // Launching Lord2.exe directly only writes the latter.
        private static int LastRunStart(string text)
        {
            int launcher = text.LastIndexOf(Lord2Shared.GameLaunch.LaunchHeader, StringComparison.Ordinal);
            int proxy = text.LastIndexOf(ProxyHeader, StringComparison.Ordinal);
            int marker = launcher;
            if (launcher < 0) marker = proxy;
            else if (proxy > launcher)
            {
                // Only inspect the lines between the most recent two headers.
                // A completed or failed launch cannot own a later direct run.
                foreach (string boundary in RunBoundaries)
                {
                    if (text.IndexOf(boundary, launcher, proxy - launcher, StringComparison.Ordinal) < 0) continue;
                    marker = proxy;
                    break;
                }
            }
            return marker <= 0 ? marker : text.LastIndexOf('\n', marker) + 1;
        }
    }
}
