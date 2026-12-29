using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace Gorky17Trainer
{
    // Gorky 17 "other.dat" layout:
    //   uint32 entry count, padded to 32 bytes
    //   count * 128-byte records: uint32 offset, uint32 size, 8-byte timestamp, char name[112]
    //   file data
    internal sealed class Entry
    {
        public int Index;
        public uint Offset;
        public uint Size;
        public string Name;
    }

    internal static class GameArchive
    {
        private const int HeaderSize = 32;
        private const int RecordSize = 128;

        // Latin-1 maps every byte to one char, so text round-trips unchanged.
        public static readonly Encoding Text = Encoding.GetEncoding(28591);

        public static List<Entry> ReadTable(Stream s)
        {
            s.Position = 0;
            var reader = new BinaryReader(s);
            uint count = reader.ReadUInt32();
            if (count > 100000 || HeaderSize + (long)count * RecordSize > s.Length)
                throw new InvalidDataException("Not a Gorky 17 archive.");

            var entries = new List<Entry>((int)count);
            for (int i = 0; i < count; i++)
            {
                s.Position = HeaderSize + (long)i * RecordSize;
                byte[] record = reader.ReadBytes(RecordSize);
                int end = Array.IndexOf(record, (byte)0, 16);
                if (end < 0) end = RecordSize;
                entries.Add(new Entry
                {
                    Index = i,
                    Offset = BitConverter.ToUInt32(record, 0),
                    Size = BitConverter.ToUInt32(record, 4),
                    Name = Text.GetString(record, 16, end - 16)
                });
            }
            return entries;
        }

        public static byte[] ReadData(Stream s, uint offset, uint size)
        {
            s.Position = offset;
            var data = new byte[size];
            int done = 0;
            while (done < data.Length)
            {
                int n = s.Read(data, done, data.Length - done);
                if (n == 0) throw new EndOfStreamException("Archive is truncated.");
                done += n;
            }
            return data;
        }

        // Builds the start of an archive whose list of files changed. Files are found by binary search, so the
        // list stays sorted; the last record is always an empty one. A longer list covers the first files,
        // whose data has to move: "tail" receives everything to be written from tailStart on.
        public static byte[] Rebuild(byte[] original, ICollection<int> removed, IDictionary<int, byte[]> changed,
            IEnumerable<KeyValuePair<string, byte[]>> added, long tailStart, Stream tail)
        {
            var records = new List<byte[]>();
            var names = new List<string>();
            var contents = new List<byte[]>();      // null = leave the data where it is
            foreach (Entry e in ReadTable(new MemoryStream(original)))
            {
                if (removed.Contains(e.Index)) continue;
                var record = new byte[RecordSize];
                Array.Copy(original, HeaderSize + e.Index * RecordSize, record, 0, RecordSize);
                byte[] content;
                changed.TryGetValue(e.Index, out content);
                records.Add(record);
                names.Add(e.Name);
                contents.Add(content);
            }
            foreach (var file in added)
            {
                string name = file.Key.ToLowerInvariant();
                int at = 0;
                while (at < names.Count && names[at].Length > 0 && string.CompareOrdinal(names[at], name) < 0) at++;
                if (at < names.Count && names[at] == name) throw new InvalidDataException("File already exists: " + name);
                var record = new byte[RecordSize];
                byte[] text = Text.GetBytes(name);
                if (text.Length > RecordSize - 16 - 3) throw new InvalidDataException("Name too long: " + name);
                text.CopyTo(record, 16);
                record[16 + text.Length + 1] = (byte)'s';   // marks a script, as in the original records
                records.Insert(at, record);
                names.Insert(at, name);
                contents.Insert(at, file.Value);
            }

            var head = new byte[HeaderSize + records.Count * RecordSize];
            Array.Copy(original, head, HeaderSize);
            BitConverter.GetBytes(records.Count).CopyTo(head, 0);
            for (int i = 0; i < records.Count; i++)
            {
                byte[] record = records[i], content = contents[i];
                uint offset = BitConverter.ToUInt32(record, 0), size = BitConverter.ToUInt32(record, 4);
                if (content == null && size > 0 && offset < head.Length)
                {
                    content = new byte[size];
                    Array.Copy(original, (int)offset, content, 0, (int)size);
                }
                if (content != null)
                {
                    while ((tailStart + tail.Position) % 32 != 0) tail.WriteByte(0);
                    BitConverter.GetBytes(checked((uint)(tailStart + tail.Position))).CopyTo(record, 0);
                    BitConverter.GetBytes(content.Length).CopyTo(record, 4);
                    tail.Write(content, 0, content.Length);
                }
                record.CopyTo(head, HeaderSize + i * RecordSize);
            }
            return head;
        }

        public static void WriteLocation(Stream s, int index, uint offset, uint size)
        {
            s.Position = HeaderSize + (long)index * RecordSize;
            var writer = new BinaryWriter(s);
            writer.Write(offset);
            writer.Write(size);
            writer.Flush();
        }
    }
}
