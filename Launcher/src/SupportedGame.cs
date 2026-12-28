using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace Lord2Shared
{
    internal static class SupportedGame
    {
        internal static readonly string[] CoreResFiles = {
            "CONTROL.RES", "LANGUAGE.RES", "MENU.RES", "SHOW.RES", "STATION.RES", "THING.RES", "WAVE.RES"
        };
        private static readonly string[] CdDataStaticFiles = {
            "GROUND.RES", "0.msn", "1.msn", "2.msn", "3.msn", "4.msn", "5.msn",
            "6.msn", "7.msn", "8.msn", "9.msn", "10.msn", "11.msn", "12.msn", "13.msn",
            "14.msn", "15.msn", "16.msn", "17.msn"
        };
        internal static readonly string[] CdDataAviFiles = {
            "Name.avi", "END.AVI", "M0.AVI", "M1.AVI", "M2.AVI", "M3.AVI", "M4.AVI"
        };
        internal static readonly HashSet<string> CabinetFiles =
            new HashSet<string>(CoreResFiles, StringComparer.OrdinalIgnoreCase) { "Lord2.exe", "MYGAME.INI" };
        internal static readonly string[] DiscFiles = CdDataStaticFiles.Concat(CdDataAviFiles).ToArray();
        internal static readonly string[] PatchBinaries = { "ddraw.dll", "DdrawProxyImpl.dll" };
        internal static readonly string[] PatchFiles = PatchBinaries.Concat(new[] { "lord2patch.ini" }).ToArray();

        public static void RequireExecutable(string gameDir)
        {
            string path = Path.Combine(gameDir, "Lord2.exe");
            if (!File.Exists(path) || !IsX86Image(path, true))
                throw new InvalidDataException("缺少可读取的 32 位游戏主程序或文件不完整：" + path);
        }

        // Check the directory table and entry extents without reading asset payloads.
        private static void CheckRes(BinaryReader reader)
        {
            const string magic = "ResFileofZ.Yaoin1997.9V2.0";
            if (Encoding.ASCII.GetString(reader.ReadBytes(magic.Length)) != magic)
                throw new InvalidDataException("invalid RES header");
            reader.BaseStream.Position = 31;
            int count = reader.ReadUInt16();
            long start = reader.ReadUInt32();
            long size = reader.BaseStream.Length;
            if (count == 0 || start < 37 + count * 25 || start > size)
                throw new InvalidDataException("invalid RES directory");
            for (int i = 0; i < count; ++i)
            {
                reader.BaseStream.Position = 37 + i * 25 + 13;
                long length = reader.ReadUInt32();
                reader.ReadUInt32();
                if (start + reader.ReadUInt32() + length > size)
                    throw new InvalidDataException("truncated RES data");
            }
        }

        public static bool ValidateWavFile(string path, out string error)
        {
            error = "";
            if (!File.Exists(path))
            {
                error = "文件不存在";
                return false;
            }
            try
            {
                using (var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                using (var reader = new BinaryReader(fs))
                {
                    if (fs.Length < 44 || Encoding.ASCII.GetString(reader.ReadBytes(4)) != "RIFF")
                        throw new InvalidDataException("无效的 RIFF 头");
                    long end = 8L + reader.ReadUInt32();
                    if (end < 44 || end > fs.Length || Encoding.ASCII.GetString(reader.ReadBytes(4)) != "WAVE")
                        throw new InvalidDataException("无效的 WAVE 头或 RIFF 长度");

                    bool hasFormat = false;
                    bool hasAudio = false;
                    while (fs.Position + 8 <= end)
                    {
                        string id = Encoding.ASCII.GetString(reader.ReadBytes(4));
                        // Promote before adding the alignment byte, including for 0xffffffff.
                        long size = reader.ReadUInt32();
                        long next = fs.Position + size + (size & 1);
                        if (next > end) throw new InvalidDataException("WAVE 数据块超出 RIFF 范围");
                        if (id == "fmt ")
                        {
                            if (size < 16 || reader.ReadUInt16() != 1 || reader.ReadUInt16() == 0 || reader.ReadUInt32() == 0)
                                throw new InvalidDataException("无效的 PCM 音频格式");
                            reader.ReadUInt32(); // byte rate
                            reader.ReadUInt16(); // block alignment
                            ushort bits = reader.ReadUInt16();
                            if (bits != 8 && bits != 16)
                                throw new InvalidDataException("仅支持 8 或 16 位 PCM 音频");
                            hasFormat = true;
                        }
                        else if (id == "data")
                        {
                            if (size == 0) throw new InvalidDataException("音频数据为空");
                            hasAudio = true;
                        }
                        if (hasFormat && hasAudio) return true;
                        fs.Position = next;
                    }
                    error = hasFormat ? "缺少 data 音频块" : "缺少 PCM fmt 块";
                }
            }
            catch (InvalidDataException ex) { error = ex.Message; }
            catch (IOException ex) { error = ex.Message; }
            catch (UnauthorizedAccessException ex) { error = ex.Message; }
            return false;
        }

        private static void CheckResource(string path)
        {
            if (path.EndsWith(".msn", StringComparison.OrdinalIgnoreCase))
            {
                SaveCompatibility.Inspect(path);
                return;
            }
            using (var reader = new BinaryReader(File.OpenRead(path)))
            {
                if (path.EndsWith(".res", StringComparison.OrdinalIgnoreCase))
                    CheckRes(reader);
                else if (reader.ReadUInt32() != 0x46464952 || reader.ReadUInt32() + 8L > reader.BaseStream.Length ||
                         reader.ReadUInt32() != 0x20495641 || reader.BaseStream.Length < 1024)
                    throw new InvalidDataException("invalid or incomplete RIFF/AVI");
            }
        }

        // Only ISO installation stages a complete set of CD data.
        public static int CheckInstallData(string gameDir, string cdDir, Action<string> log)
        {
            int errors = 0;
            Action<string> check = path =>
            {
                try { CheckResource(path); }
                catch (Exception ex)
                {
                    if (!(ex is IOException || ex is InvalidDataException || ex is UnauthorizedAccessException)) throw;
                    errors++;
                    if (log != null) log("[FAIL] " + path + " (" + ex.Message + ")");
                }
            };
            foreach (string name in CoreResFiles) check(Path.Combine(gameDir, name));
            if (cdDir != null)
                foreach (string name in DiscFiles) check(Path.Combine(cdDir, name));
            return errors;
        }

        private static bool IsX86Image(string path, bool game)
        {
            using (var reader = new BinaryReader(File.OpenRead(path)))
            {
                long size = reader.BaseStream.Length;
                if (size < 512 || reader.ReadUInt16() != 0x5A4D) return false;
                reader.BaseStream.Position = 0x3c;
                long pe = reader.ReadUInt32();
                if (pe < 0x40 || pe > size - 24) return false;
                reader.BaseStream.Position = pe;
                if (reader.ReadUInt32() != 0x4550 || reader.ReadUInt16() != 0x14c) return false;
                int count = reader.ReadUInt16();
                reader.BaseStream.Position = pe + 20;
                int optionalSize = reader.ReadUInt16();
                int flags = reader.ReadUInt16();
                long start = pe + 24 + optionalSize;
                if (count == 0 || count > 96 || optionalSize < 96 || start + count * 40L > size ||
                    (flags & 2) == 0 || reader.ReadUInt16() != 0x10b) return false;
                if (game && (flags & 0x2000) != 0) return false;
                for (int i = 0; i < count; ++i)
                {
                    reader.BaseStream.Position = start + i * 40L + 16;
                    long length = reader.ReadUInt32();
                    if (length + reader.ReadUInt32() > size) return false;
                }
                return true;
            }
        }

        private static bool IsPatchAssembly(string path)
        {
            return IsX86Image(path, false) && string.Equals(System.Reflection.AssemblyName.GetAssemblyName(path).Name,
                Path.GetFileNameWithoutExtension(path), StringComparison.OrdinalIgnoreCase);
        }

        public static int CheckPatchFiles(string gameDir, Action<string> log)
        {
            int errors = 0;
            foreach (string name in PatchFiles)
            {
                string path = Path.Combine(gameDir, name);
                bool ok = false;
                string why = "";
                try
                {
                    ok = File.Exists(path) && (name == "lord2patch.ini"
                        ? new FileInfo(path).Length > 0 : IsPatchAssembly(path));
                }
                catch (Exception ex) { why = " (" + ex.Message + ")"; }
                if (!ok) errors++;
                if (log != null) log((ok ? "[OK] " : "[FAIL] ") + path + why);
            }
            return errors;
        }
    }
}
