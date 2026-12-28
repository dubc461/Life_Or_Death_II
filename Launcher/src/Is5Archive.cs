using System;
using System.IO;
using System.IO.Compression;
using System.Text;
using Lord2Shared;

namespace Lord2Dist
{
    // LOD2 data1.cab (ISc(, 0x01000004). The root contains nine single-player
    // files and no subdirectories. Each compressed chunk has its own 16-bit
    // length and an independent DEFLATE stream producing at most 10 KiB.
    internal sealed class Is5Archive : GameArchive
    {
        const int BlockBytes = 10240;

        static void Require(bool ok, string detail)
        {
            if (!ok) throw new InvalidDataException("不支持或不完整的 LOD2 data1.cab：" + detail);
        }

        public Is5Archive(Stream input) : base(input)
        {
            using (var reader = new BinaryReader(input, Encoding.ASCII, true))
            {
                Require(reader.ReadUInt32() == 0x28635349 && reader.ReadUInt32() == 0x01000004, "ISc( 版本");
                input.Position = 12;
                long descriptor = reader.ReadUInt32();
                input.Position = descriptor + 12;
                long table = descriptor + reader.ReadUInt32();
                input.Position = descriptor + 20;
                long length = reader.ReadUInt32();
                input.Position = descriptor + 28;
                Require(reader.ReadUInt32() == 1, "目录表");
                input.Position = descriptor + 40;
                Require(reader.ReadUInt32() == SupportedGame.CabinetFiles.Count, "文件数");
                Require(length >= 40 && length < 1024 * 1024 && table + length <= input.Length, "文件表范围");
                input.Position = table;
                byte[] rows = reader.ReadBytes((int)length);
                int root = BitConverter.ToInt32(rows, 0);
                Require(root >= 0 && root < length && rows[root] == 0, "根目录");
                for (int i = 0; i < SupportedGame.CabinetFiles.Count; i++)
                {
                    int pos = BitConverter.ToInt32(rows, 4 + i * 4);
                    Require(pos >= 40 && pos <= length - 42, "文件描述符");
                    int str = BitConverter.ToInt32(rows, pos);
                    Require(str >= 0 && str < length, "名称偏移");
                    int end = Array.IndexOf(rows, (byte)0, str);
                    Require(end > str, "文件名");
                    string name = Encoding.ASCII.GetString(rows, str, end - str);
                    Require(BitConverter.ToUInt32(rows, pos + 4) == 0 && BitConverter.ToUInt16(rows, pos + 8) == 4, name);
                    var entry = new ArchiveEntry {
                        Name = name, UncompressedSize = BitConverter.ToUInt32(rows, pos + 10),
                        CompressedSize = BitConverter.ToUInt32(rows, pos + 14),
                        DosDate = BitConverter.ToUInt16(rows, pos + 22), DosTime = BitConverter.ToUInt16(rows, pos + 26),
                        DataOffset = BitConverter.ToUInt32(rows, pos + 38)
                    };
                    Require(entry.DataOffset >= table + length, name);
                    AddFile(entry);
                }
            }
        }

        protected override void Unpack(ArchiveEntry entry, Stream output, Action<long> progress)
        {
            using (var reader = new BinaryReader(Source, Encoding.ASCII, true))
            {
                long end = (long)entry.DataOffset + entry.CompressedSize;
                byte[] packed = new byte[65535], buffer = new byte[BlockBytes];
                long pending = 0;
                while (Source.Position < end)
                {
                    Require(end - Source.Position >= 2, entry.Name);
                    int n = reader.ReadUInt16();
                    Require(n > 0 && n <= end - Source.Position, entry.Name);
                    for (int pos = 0; pos < n; )
                    {
                        int size = reader.Read(packed, pos, n - pos);
                        Require(size > 0, entry.Name);
                        pos += size;
                    }
                    int want = (int)Math.Min(BlockBytes, entry.UncompressedSize - output.Position);
                    Require(want > 0, entry.Name);
                    using (var compressed = new MemoryStream(packed, 0, n, false))
                    using (var block = new DeflateStream(compressed, CompressionMode.Decompress))
                    {
                        for (int done = 0; done < want; )
                        {
                            int got = block.Read(buffer, done, want - done);
                            Require(got > 0, entry.Name);
                            done += got;
                        }
                        Require(block.ReadByte() == -1, entry.Name);
                    }
                    output.Write(buffer, 0, want);
                    pending += want;
                    if (pending >= 1024 * 1024 && progress != null) { progress(pending); pending = 0; }
                }
                Require(output.Position == entry.UncompressedSize, entry.Name);
                if (pending > 0 && progress != null) progress(pending);
            }
        }
    }
}
