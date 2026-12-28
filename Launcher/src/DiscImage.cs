using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Lord2Shared;

namespace Lord2Dist
{
    // Read only the game payload from ISO 9660 / Joliet. Keep autorun, drivers,
    // and installers off the filesystem. No drive letters needed on ISO9660 media.
    public sealed class DiscSession : IDisposable
    {
        internal const string Is3Path = @"INSTALL\_SETUP.1";
        internal const string Is5Path = @"INSTALL\data1.cab";
        const int Sector = 2048;
        readonly FileStream source;
        internal string SourcePath { get { return source.Name; } }
        readonly byte[] sector = new byte[Sector];
        readonly HashSet<string> wanted = new HashSet<string>(SupportedGame.DiscFiles, StringComparer.OrdinalIgnoreCase)
        {
            Is3Path, Is5Path, GameResources.Track2Name, GameResources.Track3Name,
            @"CDDA\" + GameResources.Track2Name, @"CDDA\" + GameResources.Track3Name
        };
        readonly Dictionary<string, Member> members = new Dictionary<string, Member>(StringComparer.OrdinalIgnoreCase);
        long limit;
        bool joliet;

        sealed class Member
        {
            public long Lba, Length;
        }

        internal static bool IsIsoFile(string path)
        {
            return File.Exists(path) && string.Equals(Path.GetExtension(path), ".iso", StringComparison.OrdinalIgnoreCase);
        }

        public static string AutoDetectDiscSource(string exeDir)
        {
            string env = Environment.GetEnvironmentVariable("LORD2_DISC_DIR");
            if (IsIsoFile(env)) return Path.GetFullPath(env);
            if (string.IsNullOrEmpty(exeDir)) return null;
            var dir = new DirectoryInfo(exeDir);
            for (int i = 0; i < 2 && dir != null; i++, dir = dir.Parent)
            {
                foreach (string name in new[] { "LoD2.iso", "Lord2_MoRiChuanShuo_CD.iso" })
                {
                    string path = Path.Combine(dir.FullName, name);
                    if (IsIsoFile(path)) return path;
                }
            }
            return null;
        }

        public static DiscSession Open(string path)
        {
            if (!IsIsoFile(path)) throw new InvalidDataException("请选择存在的 .iso 镜像文件。");
            var session = new DiscSession(path);
            try
            {
                if (!session.ReadIndex())
                    throw new InvalidDataException("请选择包含 INSTALL 安装包、GROUND.RES 和 0.msn 的 ISO 9660 或 Joliet 游戏光盘。");
                return session;
            }
            catch { session.Dispose(); throw; }
        }

        DiscSession(string path)
        {
            source = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 256 * 1024);
            limit = source.Length / Sector;
        }

        public void Dispose() { source.Dispose(); }

        void ReadSector(long lba)
        {
            if (lba < 0 || lba >= limit) throw new InvalidDataException("光盘数据超出卷范围。");
            if (source.Position != lba * Sector) source.Position = lba * Sector;
            for (int n = 0; n < Sector; )
            {
                int got = source.Read(sector, n, Sector - n);
                if (got == 0) throw new EndOfStreamException();
                n += got;
            }
        }

        static Member Entry(byte[] b, int pos)
        {
            return new Member { Lba = BitConverter.ToUInt32(b, pos + 2), Length = BitConverter.ToUInt32(b, pos + 10) };
        }

        bool ReadIndex()
        {
            Member root = null;
            for (int i = 16; i < Math.Min(64L, limit); i++)
            {
                ReadSector(i);
                if (Encoding.ASCII.GetString(sector, 1, 5) != "CD001") return false;
                int kind = sector[0];
                if (kind == 255) break;
                bool supplementary = kind == 2 && sector[88] == 0x25 && sector[89] == 0x2f;
                if (kind != 1 && !supplementary) continue;
                if (BitConverter.ToUInt16(sector, 128) != Sector) return false;
                long volume = BitConverter.ToUInt32(sector, 80);
                if (volume > limit || volume <= i) throw new InvalidDataException("镜像不完整或卷长度无效。");
                limit = volume;
                root = Entry(sector, 156);
                joliet = supplementary;
                if (joliet) break;
            }
            if (root == null) return false;
            ReadDirectory("", root);
            return (Contains(Is5Path) || Contains(Is3Path)) &&
                Contains("GROUND.RES") && Contains("0.msn");
        }

        void ReadDirectory(string parent, Member dir)
        {
            if (dir.Length <= 0 || dir.Length > 1024 * 1024) throw new InvalidDataException("光盘目录长度无效。");
            byte[] page = new byte[Sector];
            for (int k = 0; k * Sector < dir.Length; k++)
            {
                ReadSector(dir.Lba + k);
                Buffer.BlockCopy(sector, 0, page, 0, Sector);
                int used = (int)Math.Min(Sector, dir.Length - k * Sector);
                for (int p = 0; p < used && page[p] != 0; p += page[p])
                {
                    int len = page[p];
                    if (len < 34 || p + len > used || page[p + 32] + 33 > len)
                        throw new InvalidDataException("光盘目录记录不完整。");
                    int n = page[p + 32];
                    if (n <= 1) continue;
                    string name = (joliet ? Encoding.BigEndianUnicode : Encoding.ASCII).GetString(page, p + 33, n);
                    name = name.Split(';')[0].TrimEnd('.');
                    if (name.Length == 0 || name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0) continue;
                    Member m = Entry(page, p);
                    if ((page[p + 25] & 2) != 0)
                    {
                        if (parent.Length == 0 && (name.Equals("INSTALL", StringComparison.OrdinalIgnoreCase) ||
                            name.Equals("CDDA", StringComparison.OrdinalIgnoreCase)))
                            ReadDirectory(name, m);
                        continue;
                    }
                    string rel = Path.Combine(parent, name);
                    if (!wanted.Contains(rel)) continue;
                    if (m.Length <= 0 || m.Lba + (m.Length + Sector - 1) / Sector > limit || (page[p + 25] & 128) != 0)
                        throw new InvalidDataException("不完整或跨段的光盘文件：" + rel);
                    if (Contains(rel)) throw new InvalidDataException("光盘文件重复：" + rel);
                    members.Add(rel, m);
                }
            }
        }

        internal bool Contains(string name) { return members.ContainsKey(name); }

        internal long GetLength(string name)
        {
            Member member;
            if (!members.TryGetValue(name, out member))
                throw new FileNotFoundException("光盘中缺少文件：" + name);
            return member.Length;
        }

        internal Stream OpenFile(string name)
        {
            long length = GetLength(name);
            return new MemberStream(source, members[name].Lba * Sector, length);
        }

        // Each archive reader sees offsets relative to its own ISO member. No
        // mount, temporary ISO tree, or access outside that member is needed.
        sealed class MemberStream : Stream
        {
            readonly FileStream file;
            readonly long start, length;
            long position;

            internal MemberStream(FileStream file, long start, long length)
            {
                this.file = file;
                this.start = start;
                this.length = length;
            }

            public override bool CanRead { get { return true; } }
            public override bool CanSeek { get { return true; } }
            public override bool CanWrite { get { return false; } }
            public override long Length { get { return length; } }
            public override long Position
            {
                get { return position; }
                set
                {
                    if (value < 0 || value > length) throw new InvalidDataException("安装包偏移超出光盘文件范围。");
                    position = value;
                }
            }

            public override long Seek(long offset, SeekOrigin origin)
            {
                switch (origin)
                {
                    case SeekOrigin.Begin: Position = offset; break;
                    case SeekOrigin.Current: Position = checked(position + offset); break;
                    case SeekOrigin.End: Position = checked(length + offset); break;
                    default: throw new ArgumentOutOfRangeException("origin");
                }
                return position;
            }

            public override int Read(byte[] buffer, int offset, int count)
            {
                if (position == length || count == 0) return 0;
                if (file.Position != start + position) file.Position = start + position;
                int got = file.Read(buffer, offset, (int)Math.Min(count, length - position));
                if (got == 0) throw new EndOfStreamException("光盘文件不完整。");
                position += got;
                return got;
            }

            public override void Flush() { }
            public override void SetLength(long value) { throw new NotSupportedException(); }
            public override void Write(byte[] buffer, int offset, int count) { throw new NotSupportedException(); }
        }
    }
}
