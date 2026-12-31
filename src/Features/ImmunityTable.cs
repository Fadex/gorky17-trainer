using System;
using System.Collections.Generic;

namespace Gorky17Trainer
{
    // The monsters' immunities and minimum armor. The game keeps them in its exe, not in the scripts:
    // the pr... flags in the enemy scripts are leftovers it never reads.
    // Its list has only monsters. The human soldiers at the end are added by the trainer.
    internal sealed class Immunities
    {
        // Same order as in the game's table.
        public static readonly string[] Keys =
            { "prFire", "prElect", "prDist", "prEnergy", "prFreeze", "prTranq", "prGas", "prFlam" };

        public readonly string File;
        public readonly int NameId;
        public readonly int Armor;
        public readonly bool HasAlly;       // a friendly character uses the same record
        public bool Human { get { return File.StartsWith("ft_c_", StringComparison.OrdinalIgnoreCase); } }
        private readonly string flags;      // one digit per key

        private Immunities(string enemy, int nameId, string flags, int armor, bool hasAlly = false)
        {
            File = "ft_" + enemy + ".ss";
            NameId = nameId;
            this.flags = flags;
            Armor = armor;
            HasAlly = hasAlly;
        }

        public int Value(int key) { return flags[key] - '0'; }

        // The same as in OpenGorky's table; "record" is this monster's in the trainer's table, null = original values
        public byte[] OpenGorkyRow(byte[] record)
        {
            var row = new byte[16];
            BitConverter.GetBytes(NameId).CopyTo(row, 0);
            BitConverter.GetBytes(record == null ? -(Armor + 1) : BitConverter.ToInt32(record, 0x24)).CopyTo(row, 4);
            for (int k = 0; k < Keys.Length; k++) row[8 + k] = (byte)(record == null ? Value(k) : BitConverter.ToInt32(record, 4 * (k + 1)));
            return row;
        }

        public static Immunities Find(string file)
        {
            return Array.Find(Table, m => m.File.Equals(file, StringComparison.OrdinalIgnoreCase));
        }

        public static readonly Immunities[] Table =
        {
            new Immunities("cripple", 125, "00100110", 1),
            new Immunities("cutterpill", 105, "10000000", 1),
            new Immunities("fang", 107, "00000000", 2),
            new Immunities("fatman", 124, "01111011", 2),
            new Immunities("garcia", 101, "00000000", 1),
            new Immunities("grandma", 113, "00100010", 1),
            new Immunities("grandma_child", 114, "00100000", 0),
            new Immunities("guard", 131, "00110100", 2),
            new Immunities("harvester", 122, "00110100", 2),
            new Immunities("headnail", 118, "00000000", 1),
            new Immunities("hornet", 128, "00000010", 1),
            new Immunities("hound", 108, "00010000", 0),
            new Immunities("incubus", 138, "00110110", 2),
            new Immunities("invisible", 120, "11111111", 1),
            new Immunities("jetelmer", 100, "10010000", 1),
            new Immunities("judge", 115, "00100000", 1),
            new Immunities("judge_child", 116, "00100000", 0),
            new Immunities("lilith", 129, "00100100", 1),
            new Immunities("child", 135, "00100100", 1, true),
            new Immunities("lucy", 137, "00100100", 1),
            new Immunities("medusa", 119, "00110100", 1, true),
            new Immunities("messiah", 139, "10101110", 1),
            new Immunities("needle", 130, "01010000", 1),
            new Immunities("paingod", 121, "10001011", 0),
            new Immunities("puppet", 132, "10100000", 2),
            new Immunities("rc28", 106, "01000000", 0),
            new Immunities("reverendinsect", 126, "00011100", 2),
            new Immunities("schizo", 136, "00101011", 2),
            new Immunities("shogoth", 117, "00000000", 1),
            new Immunities("siner", 109, "01000000", 0),
            new Immunities("sisterofmercy", 123, "11000001", 2),
            new Immunities("smokerider", 110, "11111011", 1),
            new Immunities("sphinx", 102, "00000000", 0),
            new Immunities("squeaker", 133, "00100110", 2),
            new Immunities("stinger", 127, "10110000", 1),
            new Immunities("c_nato", 25, "00000000", 1),
            new Immunities("c_kozov", 27, "00000000", 1),
            new Immunities("c_specnaz", 28, "00000000", 1),
            new Immunities("c_lamare", 142, "00000000", 1, true)
        };
    }

    internal sealed class ImmunityFeature : IFeature
    {
        // The routine that fills the table when the game starts. It is 6 KB of single assignments,
        // so a copy loop, the new table and the savegame fix below all fit in its place.
        private const int MergeAt = 0x20, TableAt = 0x100;

        // Loading a save replaces the table with the save's copy; this jump follows that.
        private const int LoadContinue = -0xD5;     // where the loader goes on, from AfterLoad

        private const int Record = 0x30, Capacity = 50, CountOffset = Record * Capacity;
        private const int TableSize = CountOffset + 4;

        public void Apply(GameData data, Profile profile)
        {
            byte[] table = BuildTable(profile);
            if (table == null) return;
            if (TableAt + table.Length > ExeVersion.FillSize) throw new InvalidOperationException("Immunity table does not fit.");
            var code = new byte[TableAt + table.Length];
            ExeVersion exe = data.Exe.Version;
            Put(code, 0, FillCode(exe));
            Put(code, MergeAt, MergeCode(exe));
            Put(code, TableAt, table);
            data.Exe.Write(exe.ImmunityFill, code);
            data.Exe.Write(exe.AfterLoad, Jump(exe.AfterLoad, exe.ImmunityFill + MergeAt));
            if (data.OpenGorky == null) return;
            var rows = new List<byte[]>();
            for (int r = 0; r < Immunities.Table.Length; r++)
            {
                var record = new byte[Record];
                Array.Copy(table, r * Record, record, 0, Record);
                rows.Add(Immunities.Table[r].OpenGorkyRow(record));
            }
            data.OpenGorky.SetImmunities(rows);
        }

        // null if the profile leaves everything as it was
        private static byte[] BuildTable(Profile profile)
        {
            bool changed = false;
            var table = new byte[TableSize];
            for (int r = 0; r < Immunities.Table.Length; r++)
            {
                Immunities monster = Immunities.Table[r];
                int at = r * Record, wanted;
                Put(table, at, BitConverter.GetBytes(monster.NameId));
                for (int k = 0; k < Immunities.Keys.Length; k++)
                {
                    int value = monster.Value(k);
                    if (profile.Values.TryGetValue(Profile.Key(monster.File, Immunities.Keys[k]), out wanted) && (wanted != 0) != (value != 0))
                    {
                        value = wanted != 0 ? 1 : 0;
                        changed = true;
                    }
                    Put(table, at + 4 * (k + 1), BitConverter.GetBytes(value));
                }
                // The game uses the higher of this and the script's armor. Raising is done in the script,
                // where an ally with the same record can be left alone.
                int armor = monster.Armor;
                if (profile.Values.TryGetValue(Profile.Key(monster.File, "armor"), out wanted) && wanted < armor)
                {
                    armor = Math.Max(0, wanted);
                    changed = true;
                }
                Put(table, at + 0x24, BitConverter.GetBytes(-(armor + 1)));     // negative = not discovered yet
            }
            Put(table, CountOffset, BitConverter.GetBytes(Immunities.Table.Length));
            return changed ? table : null;
        }

        private static byte[] FillCode(ExeVersion exe)
        {
            var c = new List<byte> { 0x56, 0x57 };                              // push esi / push edi
            c.Add(0xBE); c.AddRange(BitConverter.GetBytes(exe.ImmunityFill + TableAt));           // mov esi, new table
            c.AddRange(new byte[] { 0x8B, 0xF9 });                              // mov edi, ecx
            c.Add(0xB9); c.AddRange(BitConverter.GetBytes(TableSize / 4));      // mov ecx, size
            c.AddRange(new byte[] { 0xF3, 0xA5, 0x5F, 0x5E, 0xC3 });            // rep movsd / pop edi / pop esi / ret
            return c.ToArray();
        }

        // Puts the new immunities over the save's, but keeps what the player has already discovered:
        // 2 instead of 1 for an immunity, positive instead of negative for armor.
        // The save may be from the original game, whose list is shorter.
        private static byte[] MergeCode(ExeVersion exe)
        {
            var c = new List<byte> { 0x60 };                                    // pushad
            c.Add(0xBE); c.AddRange(BitConverter.GetBytes(exe.ImmunityFill + TableAt));           // mov esi, new table
            c.Add(0xBF); c.AddRange(BitConverter.GetBytes(exe.ImmunityTable));          // mov edi, live table
            c.Add(0xB9); c.AddRange(BitConverter.GetBytes(Immunities.Table.Length));    // mov ecx, records
            c.AddRange(new byte[]
            {
                                                        // record:
                0x8B, 0x06,                             //   mov eax, [esi]
                0x89, 0x07,                             //   mov [edi], eax
                0xBA, 0x01, 0x00, 0x00, 0x00,           //   mov edx, 1
                                                        // immunity:
                0x8B, 0x04, 0x96,                       //   mov eax, [esi+edx*4]
                0x85, 0xC0,                             //   test eax, eax
                0x74, 0x08,                             //   jz store
                0x83, 0x3C, 0x97, 0x02,                 //   cmp dword [edi+edx*4], 2
                0x75, 0x02,                             //   jne store
                0xB0, 0x02,                             //   mov al, 2
                                                        // store:
                0x89, 0x04, 0x97,                       //   mov [edi+edx*4], eax
                0x42,                                   //   inc edx
                0x83, 0xFA, 0x09,                       //   cmp edx, 9
                0x72, 0xE8,                             //   jb immunity
                0x8B, 0x46, 0x24,                       //   mov eax, [esi+24h]
                0x83, 0x7F, 0x24, 0x00,                 //   cmp dword [edi+24h], 0
                0x7E, 0x02,                             //   jle armor
                0xF7, 0xD8,                             //   neg eax
                                                        // armor:
                0x89, 0x47, 0x24,                       //   mov [edi+24h], eax
                0x83, 0xC6, 0x30,                       //   add esi, 30h
                0x83, 0xC7, 0x30,                       //   add edi, 30h
                0x49,                                   //   dec ecx
                0x75, 0xC8                              //   jnz record
            });
            c.AddRange(new byte[] { 0xC7, 0x05 });                              // mov dword [count], records
            c.AddRange(BitConverter.GetBytes(exe.ImmunityTable + CountOffset));
            c.AddRange(BitConverter.GetBytes(Immunities.Table.Length));
            c.Add(0x61);                                                        // popad
            c.AddRange(Jump(exe.ImmunityFill + MergeAt + c.Count, exe.AfterLoad + LoadContinue));
            return c.ToArray();
        }

        private static byte[] Jump(int from, int to)
        {
            var c = new byte[5];
            c[0] = 0xE9;
            Put(c, 1, BitConverter.GetBytes(to - (from + 5)));
            return c;
        }

        private static void Put(byte[] target, int at, byte[] bytes)
        {
            Array.Copy(bytes, 0, target, at, bytes.Length);
        }
    }
}
