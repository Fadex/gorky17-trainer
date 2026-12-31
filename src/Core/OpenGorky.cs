using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace Gorky17Trainer
{
    // What was changed in OpenGorky.exe. It is undone on its own: OpenGorky may be updated or deleted while the game stays patched.
    internal sealed class OpenGorkyPatch
    {
        public string Path;
        public long OldLength, NewLength;
        public List<ExePatch> Patches = new List<ExePatch>();
        public byte[] Section;      // written at the end of the file; not kept in the manifest

        private bool IsIn(Stream exe)
        {
            return (exe.Length == OldLength || exe.Length == NewLength) && Patches.TrueForAll(p => p.Check(exe) != ExePatch.State.Unknown);
        }

        // False if the file is gone or is another version by now, which is then left alone.
        public bool IsPresent()
        {
            if (!File.Exists(Path)) return false;
            using (var s = new FileStream(Path, FileMode.Open, FileAccess.Read, FileShare.Read)) return IsIn(s);
        }

        public void Write()
        {
            using (var s = new FileStream(Path, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            {
                s.SetLength(NewLength);
                s.Position = NewLength - Section.Length;
                s.Write(Section, 0, Section.Length);
                s.Flush();
                foreach (ExePatch p in Patches) Put(s, p.Offset, p.New);
            }
        }

        public void Undo()
        {
            if (!IsPresent()) return;
            using (var s = new FileStream(Path, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            {
                foreach (ExePatch p in Patches) Put(s, p.Offset, p.Old);
                s.Flush();
                s.SetLength(OldLength);
            }
        }

        private static void Put(Stream s, int at, byte[] bytes)
        {
            s.Position = at;
            s.Write(bytes, 0, bytes.Length);
        }
    }

    // OpenGorky (https://github.com/m1ome/opengorky) plays the original game with its own program. It reads the same archives,
    // but has its own copy of what the original keeps in gorky17.exe: tables of immunities and recharge times, and the code
    // that stuns and freezes. Longer replacements go into a new section of the file.
    //
    // New versions should not need a new trainer. So nothing depends on a version: the places are found by their contents,
    // tables whatever their layout, and a part that cannot be found for certain is left out and reported.
    internal sealed class OpenGorkyExe
    {
        public const string FileName = "OpenGorky.exe";
        private const string SectionName = "g17train";
        private const int LongestRow = 256;

        // Parts this version keeps as they are, in words for the user
        public readonly List<string> Skipped = new List<string>();

        private readonly string path;
        private readonly SortedDictionary<int, byte[]> writes = new SortedDictionary<int, byte[]>();
        private readonly List<byte> added = new List<byte>();
        private byte[] exe;
        private bool usable;
        private int header, sectionCount, sectionTable, newAddress;     // addresses are relative to the image base
        private Dictionary<int, int> recharges;                         // where each weapon class has its recharge time

        public OpenGorkyExe(string path)
        {
            this.path = path;
        }

        // Throws if this is another program.
        public static void Check(string path)
        {
            var exe = new OpenGorkyExe(path);
            if (!exe.Read() || exe.All(Encoding.ASCII.GetBytes("OpenGorky"), 1).Count == 0) throw new InvalidDataException("This is not OpenGorky for Windows:\n" + path);
        }

        private void Skip(string part)
        {
            if (!Skipped.Contains(part)) Skipped.Add(part);
        }

        // The turns a weapon class needs between shots
        public void SetRecharge(int weaponClass, int turns)
        {
            if (Read() && recharges == null) recharges = FindRecharges();
            int at;
            if (recharges != null && recharges.TryGetValue(weaponClass, out at)) writes[at] = BitConverter.GetBytes(turns);
            else Skip("recharge times");
        }

        // Enemies lose one turn less. Heroes are stunned through the same code and keep the original length.
        public void ShortenStuns(bool stun, bool freeze)
        {
            int stunAt, freezeAt, side;
            if (Read() && HasRoom && FindStuns(out stunAt, out freezeAt, out side))
            {
                if (stun) HookTurns(stunAt, side);
                if (freeze) HookTurns(freezeAt, side);
                return;
            }
            if (stun) Skip("stun length");
            if (freeze) Skip("freeze length");
        }

        // Both end in "add turns, extra / mov [fighter+turns left], turns". Which registers are used may differ.
        private const string Turns = "01 ?? 89 ?? ?? ?? 00 00";
        private const int TurnsSize = 8;

        private bool FindStuns(out int stun, out int freeze, out int side)
        {
            side = -1;
            stun = ByteCode.Only(exe, Turns + " F6 ?? ?? ?? 00 00 01", 0, exe.Length, IsTurns);
            // Freezing first puts out the fire and dries the fuel.
            freeze = ByteCode.Only(exe, "C7 ?? ?? ?? 00 00 00 00 00 00 C7 ?? ?? ?? 00 00 00 00 00 00 " + Turns, 0, exe.Length,
                at => IsTurns(at + 20) && exe[at + 1] == (0x80 | (exe[at + 23] & 7)) && exe[at + 11] == exe[at + 1]);
            if (stun < 0 || freeze < 0) return false;
            freeze += 20;
            // One routine, one kind of record
            if (Math.Abs(stun - freeze) > 0x800 || (exe[stun + 3] & 7) != (exe[freeze + 3] & 7)) return false;
            int left = BitConverter.ToInt32(exe, stun + 4);
            if (Math.Abs(left - BitConverter.ToInt32(exe, freeze + 4)) > 0x40) return false;

            // The target's side, 0 for heroes and 2 for obstacles, is read at the start: "movzx r, byte [fighter+side] / cmp r, 2"
            int start = Math.Max(0, Math.Min(stun, freeze) - 0x800);
            for (int at = start; at < Math.Min(stun, freeze); at++)
            {
                if (exe[at] != 0x0F || exe[at + 1] != 0xB6 || exe[at + 2] >> 6 != 2 || (exe[at + 2] & 7) == 4) continue;
                int compare = at + 7;
                if (exe[compare] >> 4 == 4) compare++;      // a prefix for the newer registers
                if (exe[compare] != 0x80 || exe[compare + 1] != (0xF8 | (exe[at + 2] >> 3 & 7)) || exe[compare + 2] != 2) continue;
                int offset = BitConverter.ToInt32(exe, at + 3);
                if (Math.Abs(offset - left) > 0x100) continue;
                if (side >= 0 && side != offset) return false;
                side = offset;
            }
            return side >= 0;
        }

        // The number added to is the one stored, relative to a register without extra bytes.
        private bool IsTurns(int at)
        {
            byte add = exe[at + 1], store = exe[at + 3];
            bool prefixed = at > 0 && exe[at - 1] >> 4 == 4;
            return !prefixed && add >> 6 == 3 && store >> 6 == 2 && (add & 7) == (store >> 3 & 7) && (store & 7) != 4 && (add & 7) != 4;
        }

        private void HookTurns(int at, int side)
        {
            int fighter = exe[at + 3] & 7, turns = exe[at + 1] & 7;
            var code = new List<byte> { 0x80, (byte)(0xB8 | fighter) };                 // cmp byte [fighter+side], 0
            code.AddRange(BitConverter.GetBytes(side));
            code.AddRange(new byte[] { 0x00, 0x74, 0x02, 0xFF, (byte)(0xC8 | turns) }); // je +2 / dec turns
            for (int i = 0; i < TurnsSize; i++) code.Add(exe[at + i]);
            int from = AddressOf(at), to = newAddress + added.Count;
            code.AddRange(Jump(to + code.Count, from + TurnsSize));
            var hook = new List<byte>(Jump(from, to)) { 0x90, 0x90, 0x90 };
            writes.Add(at, hook.ToArray());
            added.AddRange(code);
        }

        // One row per monster: its number, minus its armor class (1 to 3), and 8 flags of a byte each.
        // The list is longer than the original, which has no human soldiers.
        public void SetImmunities(List<byte[]> rows)
        {
            ResistTable table = Read() ? FindResists() : null;
            if (table == null)
            {
                Skip("immunities");
                return;
            }
            int count = OriginalResists;
            List<int> places = null;        // where the program refers to the table: address and number of rows
            int start = 0;                  // of a row, before the monster's number
            for (int back = 0; HasRoom && places == null && back < table.Row; back += 4)
            {
                int first = table.At - back;
                if (table.Armor < -back || table.Flags < -back || table.Armor + table.ArmorSize > table.Row - back || table.Flags + 8 > table.Row - back) continue;
                List<int> found = All(Reference(ImageBase + AddressOf(first), count), 8);
                if (found.Count == 0) continue;
                places = found;
                start = back;
            }
            if (places == null)
            {
                for (int i = 0; i < count; i++)
                {
                    writes.Add(table.At + table.Row * i + table.Armor, Part(rows[i], 4, table.ArmorSize));
                    writes.Add(table.At + table.Row * i + table.Flags, Part(rows[i], 8, 8));
                }
                for (int i = count; i < rows.Count; i++)
                    if (Array.Exists(Part(rows[i], 8, 8), flag => flag != 0)) Skip("soldiers' immunities");
                return;
            }
            while (added.Count % 16 != 0) added.Add(0);
            foreach (int place in places) writes.Add(place, Reference(ImageBase + newAddress + added.Count, rows.Count));
            foreach (byte[] values in rows)
            {
                var row = new byte[table.Row];
                Array.Copy(exe, table.At - start, row, 0, row.Length);
                ClearTexts(row);
                Array.Copy(values, 0, row, start, 4);
                Array.Copy(values, 4, row, start + table.Armor, table.ArmorSize);
                Array.Copy(values, 8, row, start + table.Flags, 8);
                added.AddRange(row);
            }
        }

        // A row's texts (address and length) are only names and notes. Windows would not correct the addresses in a copy, so they are made empty.
        private void ClearTexts(byte[] row)
        {
            long low = ImageBase, high = low + BitConverter.ToInt32(exe, header + 24 + 56);
            for (int i = 0; i + 16 <= row.Length; i += 8)
            {
                long address = BitConverter.ToInt64(row, i);
                if (address > low && address < high) new byte[8].CopyTo(row, i + 8);
            }
        }

        private static byte[] Reference(long address, int count)
        {
            var bytes = new byte[16];
            BitConverter.GetBytes(address).CopyTo(bytes, 0);
            BitConverter.GetBytes((long)count).CopyTo(bytes, 8);
            return bytes;
        }

        private static byte[] Part(byte[] bytes, int at, int size)
        {
            var part = new byte[size];
            Array.Copy(bytes, at, part, 0, size);
            return part;
        }

        // null if there is nothing to change
        public OpenGorkyPatch Patch()
        {
            if (writes.Count == 0) return null;
            var result = new OpenGorkyPatch { Path = path, OldLength = exe.Length, NewLength = exe.Length, Section = new byte[0] };
            if (added.Count > 0)
            {
                int start = Align(exe.Length, 0x200), size = Align(added.Count, 0x200);
                result.Section = new byte[size];
                added.CopyTo(result.Section);
                result.NewLength = start + size;

                var section = new byte[40];
                Encoding.ASCII.GetBytes(SectionName).CopyTo(section, 0);
                BitConverter.GetBytes(size).CopyTo(section, 8);
                BitConverter.GetBytes(newAddress).CopyTo(section, 12);
                BitConverter.GetBytes(size).CopyTo(section, 16);
                BitConverter.GetBytes(start).CopyTo(section, 20);
                BitConverter.GetBytes(0x60000020).CopyTo(section, 36);      // code, readable and executable
                writes.Add(sectionTable + 40 * sectionCount, section);
                writes.Add(header + 6, BitConverter.GetBytes((ushort)(sectionCount + 1)));
                writes.Add(header + 24 + 56, BitConverter.GetBytes(newAddress + Align(size, 0x1000)));
            }
            foreach (var w in writes) result.Patches.Add(new ExePatch { Offset = w.Key, Old = Part(exe, w.Key, w.Value.Length), New = w.Value });
            return result;
        }

        private long ImageBase { get { return BitConverter.ToInt64(exe, header + 24 + 24); } }

        // Room in the file's list of sections for one more
        private bool HasRoom
        {
            get
            {
                int end = sectionTable + 40 * (sectionCount + 1);
                return end <= BitConverter.ToInt32(exe, header + 24 + 60) && Array.TrueForAll(Part(exe, end - 40, 40), b => b == 0);
            }
        }

        // False if this is not a 64-bit Windows program
        private bool Read()
        {
            if (exe != null) return usable;
            exe = File.ReadAllBytes(path);
            if (exe.Length < 0x1000 || exe[0] != 'M' || exe[1] != 'Z') return false;
            header = BitConverter.ToInt32(exe, 0x3C);
            if (header < 0 || header > 0x400 || BitConverter.ToInt32(exe, header) != 0x4550 || BitConverter.ToUInt16(exe, header + 24) != 0x20B) return false;
            sectionCount = BitConverter.ToUInt16(exe, header + 6);
            sectionTable = header + 24 + BitConverter.ToUInt16(exe, header + 20);
            if (sectionTable + 40 * (sectionCount + 1) > 0x1000) return false;
            for (int i = 0; i < sectionCount; i++)
            {
                int s = sectionTable + 40 * i;
                if (Encoding.ASCII.GetString(exe, s, 8) == SectionName)
                    throw new InvalidDataException("This OpenGorky.exe already has the trainer's changes, made for another game folder.\n"
                        + "Open that folder in the trainer and press Restore original, or unpack OpenGorky again.");
                newAddress = Math.Max(newAddress, Align(BitConverter.ToInt32(exe, s + 12)
                    + Math.Max(BitConverter.ToInt32(exe, s + 8), BitConverter.ToInt32(exe, s + 16)), 0x1000));
            }
            return usable = true;
        }

        private int AddressOf(int offset)
        {
            for (int i = 0; i < sectionCount; i++)
            {
                int s = sectionTable + 40 * i, start = BitConverter.ToInt32(exe, s + 20);
                if (offset >= start && offset < start + BitConverter.ToInt32(exe, s + 16)) return offset - start + BitConverter.ToInt32(exe, s + 12);
            }
            return 0;
        }

        private static int OriginalResists { get { return Array.FindIndex(Immunities.Table, m => m.Human); } }

        private sealed class ResistTable
        {
            public int At, Row;                     // the first monster's number, and the size of a row
            public int Armor, ArmorSize, Flags;     // from the number
        }

        // The table must have the same monsters with the same values as the original game, in any layout. null if there is not exactly one
        private ResistTable FindResists()
        {
            int count = OriginalResists;
            ResistTable result = null;
            foreach (int at in All(BitConverter.GetBytes(Immunities.Table[0].NameId), 4))
                for (int row = 16; row <= LongestRow; row += 4)
                {
                    if (!AllRows(at, row, count, 4, m => BitConverter.GetBytes(m.NameId))) continue;
                    var table = new ResistTable { At = at, Row = row, ArmorSize = 4 };
                    if (!FindField(at, row, count, 8, m => Part(m.OpenGorkyRow(null), 8, 8), out table.Flags)) continue;
                    if (!FindField(at, row, count, 4, m => BitConverter.GetBytes(-(m.Armor + 1)), out table.Armor))
                    {
                        table.ArmorSize = 1;
                        if (!FindField(at, row, count, 1, m => new[] { (byte)-(m.Armor + 1) }, out table.Armor)) continue;
                    }
                    if (result != null) return null;
                    result = table;
                }
            return result;
        }

        private bool FindField(int at, int row, int count, int size, Func<Immunities, byte[]> value, out int offset)
        {
            for (offset = 4 - row; offset <= row - size; offset++)
                if (AllRows(at + offset, row, count, size, value)) return true;
            return false;
        }

        private bool AllRows(int at, int row, int count, int size, Func<Immunities, byte[]> value)
        {
            if (at < 0 || at + row * (count - 1) + size > exe.Length) return false;
            for (int i = 0; i < count; i++) if (!IsAt(at + row * i, value(Immunities.Table[i]))) return false;
            return true;
        }

        // The table of weapon classes: numbers from 1 up, some left out, with the recharge time somewhere in the row
        private Dictionary<int, int> FindRecharges()
        {
            Dictionary<int, int> result = null;
            foreach (int first in All(new byte[] { 1, 0, 0, 0 }, 4))
                for (int row = 8; row <= LongestRow; row += 4)
                {
                    if (Number(first + row) != 2 || Number(first + 2 * row) != 3) continue;
                    var classes = new Dictionary<int, int>();
                    for (int at = first, last = 0; Number(at) > last; at += row) classes[last = Number(at)] = at;
                    for (int offset = 4 - row; offset < row; offset += 4)
                    {
                        if (offset == 0 || !WeaponFeature.AreRecharges(c => classes.ContainsKey(c) ? Number(classes[c] + offset) : -1)) continue;
                        if (result != null) return null;
                        result = new Dictionary<int, int>();
                        foreach (var c in classes) result[c.Key] = c.Value + offset;
                    }
                }
            return result;
        }

        private int Number(int at)
        {
            return at < 0 || at + 4 > exe.Length ? -1 : BitConverter.ToInt32(exe, at);
        }

        private bool IsAt(int at, byte[] bytes)
        {
            if (at < 0 || at + bytes.Length > exe.Length) return false;
            for (int i = 0; i < bytes.Length; i++) if (exe[at + i] != bytes[i]) return false;
            return true;
        }

        private List<int> All(byte[] bytes, int step)
        {
            var result = new List<int>();
            for (int at = 0; at + bytes.Length <= exe.Length; at += step)
                if (exe[at] == bytes[0] && IsAt(at, bytes)) result.Add(at);
            return result;
        }

        private static byte[] Jump(int from, int to)
        {
            var c = new byte[5];
            c[0] = 0xE9;
            BitConverter.GetBytes(to - (from + 5)).CopyTo(c, 1);
            return c;
        }

        private static int Align(int n, int to)
        {
            return (n + to - 1) / to * to;
        }
    }

    internal static class ByteCode
    {
        // Where the code is in the file, or -1 if it is missing or there more than once. ?? = any byte
        public static int Only(byte[] exe, string code, int start, int end, Predicate<int> fits = null)
        {
            int[] wanted = Array.ConvertAll(code.Split(' '), b => b == "??" ? -1 : int.Parse(b, NumberStyles.HexNumber, CultureInfo.InvariantCulture));
            int found = -1;
            for (int at = start; at <= end - wanted.Length; at++)
            {
                int i = 0;
                while (i < wanted.Length && (wanted[i] < 0 || wanted[i] == exe[at + i])) i++;
                if (i < wanted.Length || (fits != null && !fits(at))) continue;
                if (found >= 0) return -1;
                found = at;
            }
            return found;
        }

        // Tells builds apart in a report
        public static string Describe(byte[] exe)
        {
            using (SHA256 sha = SHA256.Create())
                return exe.Length.ToString(CultureInfo.InvariantCulture) + " bytes, " + BitConverter.ToString(sha.ComputeHash(exe), 0, 8).Replace("-", "");
        }
    }
}
