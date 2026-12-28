using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace Lord2Shared
{
    // Section 1 is variable length. The next section's offset, not the
    // preview image or the file extension, is the end of the player records.
    public sealed class SaveCompatibility
    {
        const int Header = 0xA948;
        const int FixedPlayer = 574 + 5 * 24 + 24;
        const int MinMap = Header + 336 + 8 * FixedPlayer;
        const int MaxMap = MinMap + 40 * 100 * 100 * 8;
        public int MissionIndex, Money, ElapsedMs;
        public bool MissingGridData;

        static void Require(bool ok)
        {
            if (!ok) throw new InvalidDataException("Invalid or incomplete Lord2 save/mission data.");
        }

        static int AfterGrid(byte[] data, int pos, int end, int grid)
        {
            if (grid > 100 || grid * grid * 6 > end - pos) return -1;
            for (int layer = 0; layer < grid * grid * 2; layer++)
            {
                if (pos > end - 3) return -1;
                // The writer emits ONE extra byte for any nonzero count.
                pos += BitConverter.ToUInt16(data, pos + 1) == 0 ? 3 : 4;
            }
            return pos <= end ? pos : -1;
        }

        bool ReadPlayers(byte[] data)
        {
            int map = data.Length;
            int local = data[9];
            if (local >= 8) return false;
            int pos = 336;
            for (int player = 0; player < 8; player++)
            {
                if (pos > map - FixedPlayer) return false;
                if (player == local)
                {
                    Money = BitConverter.ToInt32(data, pos + 2);
                    ElapsedMs = BitConverter.ToInt32(data, pos + 570);
                }
                pos += 574;
                for (int slot = 0; slot < 5; slot++)
                {
                    if (pos > map - 24) return false;
                    int grid = BitConverter.ToUInt16(data, pos + 2);
                    bool present = BitConverter.ToUInt32(data, pos + 20) != 0;
                    pos += 24;
                    if (!present)
                    {
                        if (grid != 0) MissingGridData = true;
                        continue;
                    }
                    pos = AfterGrid(data, pos, map, grid);
                    if (pos < 0) return false;
                }
                pos += 24;
            }
            return pos == map;
        }

        public static SaveCompatibility Inspect(string path)
        {
            using (var reader = new BinaryReader(File.OpenRead(path), Encoding.ASCII))
            {
                Stream stream = reader.BaseStream;
                Require(stream.Length >= MinMap + 21L);
                Require(Encoding.ASCII.GetString(reader.ReadBytes(24)).TrimEnd('\0') == "LORD 2 SAVE FILE 1998.8");
                stream.Position = 0x20;
                Require(reader.ReadByte() == 1);
                stream.Position = 0xA934;
                Require(reader.ReadInt32() == Header);
                int map = reader.ReadInt32();
                int stations = reader.ReadInt32(), things = reader.ReadInt32(), blueprints = reader.ReadInt32();
                Require(map >= MinMap && map <= MaxMap && stations == map + 21 &&
                        things > stations && blueprints > things && blueprints <= stream.Length);
                stream.Position = Header;
                byte[] players = reader.ReadBytes(map - Header);
                Require(players.Length == map - Header);
                var info = new SaveCompatibility { MissionIndex = players[8] };
                Require(info.ReadPlayers(players));
                return info;
            }
        }

        public static int MissionFromName(string file)
        {
            if (!file.EndsWith(".msn", StringComparison.OrdinalIgnoreCase)) return -1;
            string stem = Path.GetFileNameWithoutExtension(file);
            if (stem.Length < 1 || stem.Length > 2) return -1;
            int value = 0;
            foreach (char digit in stem)
            {
                if (digit < '0' || digit > '9') return -1;
                value = 10 * value + digit - '0';
            }
            return value <= 17 ? value : -1;
        }

        public static string StageForBoot(string gameDir, string source, Action<string> log)
        {
            if (string.IsNullOrWhiteSpace(source)) throw new ArgumentException("Missing save path.");
            string full = Path.GetFullPath(Path.Combine(gameDir, source));
            string root = Path.GetFullPath(gameDir).TrimEnd('\\', '/') + "\\";
            bool msn = full.EndsWith(".msn", StringComparison.OrdinalIgnoreCase);
            Require(msn || full.EndsWith(".sav", StringComparison.OrdinalIgnoreCase));
            SaveCompatibility info = Inspect(full);
            if (!msn && info.MissingGridData && log != null)
                log("WARN: Empty blueprint slot retains grid dimensions. Grid contents may be missing.");
            string extension = msn ? ".MSN" : ".SAV";
            if (full.StartsWith(root, StringComparison.OrdinalIgnoreCase) && full.EndsWith(extension, StringComparison.Ordinal))
            {
                string rel = full.Substring(root.Length);
                if (rel.Length < 200 && Array.TrueForAll(rel.ToCharArray(), c => c > 0 && c < 128)) return rel;
            }
            // The original 2.MSN and 14.MSN have a zero in the mission header.
            // Retain the numeric basename even on a lower-case or non-ASCII source path.
            int index = MissionFromName(full);
            string key = Hash(full);
            string relDir = Path.Combine("launcher_saves", "_boot", key.Substring(0, 20));
            string name = (index >= 0 ? index.ToString(System.Globalization.CultureInfo.InvariantCulture) : "LOAD") + extension;
            string dir = root;
            foreach (string part in relDir.Split('\\'))
            {
                dir = Path.Combine(dir, part);
                Directory.CreateDirectory(dir);
                if ((File.GetAttributes(dir) & FileAttributes.ReparsePoint) != 0)
                    throw new IOException("Cannot stage a save in a linked directory.");
            }
            string staged = Path.Combine(dir, name);
            if (!File.Exists(staged)) File.Copy(full, staged, false);
            Require(Hash(staged) == key);
            string result = Path.Combine(relDir, name);
            if (log != null) log("Staged boot save/mission: " + full + " -> " + result);
            return result;
        }

        // A content key keeps unrelated external files with the same name separate.
        private static string Hash(string file)
        {
            using (var stream = File.OpenRead(file))
            using (var hash = SHA256.Create())
                return BitConverter.ToString(hash.ComputeHash(stream)).Replace("-", "");
        }
    }
}
