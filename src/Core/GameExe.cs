using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;

namespace Gorky17Trainer
{
    // Bytes to replace inside gorky17.exe.
    internal sealed class ExePatch
    {
        public int Offset;
        public byte[] Old, New;

        // How the file looks at this place.
        public enum State { Original, Patched, Unknown }

        public State Check(Stream exe)
        {
            var now = new byte[Old.Length];
            exe.Position = Offset;
            int read = 0, n;
            while (read < now.Length && (n = exe.Read(now, read, now.Length - read)) > 0) read += n;
            if (read < now.Length) return State.Unknown;
            bool original = true;
            for (int i = 0; i < now.Length; i++)
            {
                if (now[i] == Old[i]) continue;
                original = false;
                if (now[i] != New[i]) return State.Unknown;
            }
            return original ? State.Original : State.Patched;   // a half-written patch counts as patched
        }

        public string ToLine()
        {
            return "exe|" + Offset.ToString(CultureInfo.InvariantCulture) + "|" + Hex(Old) + "|" + Hex(New);
        }

        public static ExePatch FromLine(string[] p)
        {
            return new ExePatch { Offset = int.Parse(p[1], CultureInfo.InvariantCulture), Old = Bytes(p[2]), New = Bytes(p[3]) };
        }

        private static string Hex(byte[] b)
        {
            return BitConverter.ToString(b).Replace("-", "");
        }

        private static byte[] Bytes(string hex)
        {
            var b = new byte[hex.Length / 2];
            for (int i = 0; i < b.Length; i++) b[i] = byte.Parse(hex.Substring(2 * i, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
            return b;
        }
    }

    // Where a build of the game has the code and variables the trainer changes. There are several builds (GOG has sold two,
    // Steam comes with two more) and people change single bytes for other reasons, so the places are found by their code.
    // Nothing is assumed: each has to be there exactly once and exactly as expected.
    internal sealed class ExeVersion
    {
        public int Stun, Freeze;    // code that sets the turns lost
        public int EnemyPhase;      // variable: not 0 while the enemies move
        public int ClassShift;      // how far the weapons' recharge times are from those in the current GOG version
        public int ImmunityFill;    // the routine that fills the immunity table when the game starts
        public int ImmunityTable;
        public int AfterLoad;       // the jump after the table was read from a save

        public const int ImageBase = 0x400000;      // in the code section, file offset = address - image base
        public const int FillSize = 0x1862;
        private const int CodeEnd = 0x107000, UsualFill = 0x4C91C0;
        private const string FillHash = "06C1D27A544A74F7B717CCBD3E4E37F7AC8BAA5C15C5CC5A26F5D1AA468F396D";    // SHA-256

        // ?? = any byte, here always part of an address
        private const string StunCode = "0F 84 6B FF FF FF 8B 3D ?? ?? ?? ?? 8B 86 B0 48 02 00 33 D2 3B FB 0F 95 C2 83 C2 02 "
            + "89 96 F4 48 02 00 DB 00 8B 86 F0 48 02 00 89 AE 10 46 02 00";
        private const string FreezeCode = "0F 84 CB 00 00 00 8B 86 B0 48 02 00 89 9E DC 48 02 00 89 9E EC 48 02 00 C7 86 64 32 00 00 64 00 00 00 "
            + "8B 0D ?? ?? ?? ?? 33 D2 3B CB 5F 0F 95 C2 83 C2 02 89 96 E0 48 02 00 DB 00 89 AE 10 46 02 00";
        private const string FillCall = "B9 ?? ?? ?? ?? E9 06 00 00 00 90 90 90 90 90 90 8B C1 53 33 C9 55 89 88 60 09 00 00";
        private const string LoadCode = "68 64 09 00 00 68 ?? ?? ?? ?? 8D 4C 24 18 E8 ?? ?? ?? ?? E9 26 FF FF FF";

        // null if this is not the game's program file, or one with other code in these places
        public static ExeVersion Find(byte[] exe)
        {
            if (!IsLaidOutAsUsual(exe)) return null;
            int stun = Only(exe, StunCode), freeze = Only(exe, FreezeCode), fill = Only(exe, FillCall), load = Only(exe, LoadCode);
            if (stun < 0 || freeze < 0 || fill < 0 || load < 0) return null;
            var v = new ExeVersion
            {
                Stun = ImageBase + stun + 6, Freeze = ImageBase + freeze + 6, EnemyPhase = BitConverter.ToInt32(exe, stun + 8),
                ImmunityFill = ImageBase + fill + 16, ImmunityTable = BitConverter.ToInt32(exe, fill + 1), AfterLoad = ImageBase + load + 19
            };
            v.ClassShift = v.ImmunityFill - UsualFill;
            if (BitConverter.ToInt32(exe, freeze + 36) != v.EnemyPhase || BitConverter.ToInt32(exe, load + 6) != v.ImmunityTable) return null;
            using (SHA256 sha = SHA256.Create())
                if (BitConverter.ToString(sha.ComputeHash(exe, fill + 16, FillSize)).Replace("-", "") != FillHash) return null;
            return WeaponFeature.HasRechargeTimes(exe, v.ClassShift - ImageBase) ? v : null;
        }

        // The code section starts at the same place in the file and in memory.
        private static bool IsLaidOutAsUsual(byte[] exe)
        {
            if (exe.Length < CodeEnd || exe[0] != 'M' || exe[1] != 'Z') return false;
            int pe = BitConverter.ToInt32(exe, 0x3C);
            if (pe < 0 || pe > 0x800 || BitConverter.ToInt32(exe, pe) != 0x4550) return false;
            int section = pe + 24 + BitConverter.ToUInt16(exe, pe + 20);
            return section < 0xF00 && BitConverter.ToInt32(exe, pe + 52) == ImageBase
                && BitConverter.ToInt32(exe, section + 12) == 0x1000 && BitConverter.ToInt32(exe, section + 20) == 0x1000;
        }

        // Where the code is in the file, or -1 if it is missing or there more than once
        private static int Only(byte[] exe, string code)
        {
            int[] wanted = Array.ConvertAll(code.Split(' '), b => b == "??" ? -1 : int.Parse(b, NumberStyles.HexNumber, CultureInfo.InvariantCulture));
            int found = -1;
            for (int at = 0x1000; at <= CodeEnd - wanted.Length; at++)
            {
                int i = 0;
                while (i < wanted.Length && (wanted[i] < 0 || wanted[i] == exe[at + i])) i++;
                if (i < wanted.Length) continue;
                if (found >= 0) return -1;
                found = at;
            }
            return found;
        }
    }

    // Collects code changes by address and turns them into patches of the game's program file.
    internal sealed class GameExe
    {
        public const string FileName = "gorky17.exe";

        private readonly SortedDictionary<int, byte[]> writes = new SortedDictionary<int, byte[]>();
        private readonly string path;
        private byte[] original;
        private ExeVersion version;

        public GameExe(string gameDir)
        {
            path = Path.Combine(gameDir, FileName);
        }

        // Which build this is. Only for the original file, so not while a patch is applied.
        public ExeVersion Version
        {
            get
            {
                if (version != null) return version;
                original = File.Exists(path) ? File.ReadAllBytes(path) : new byte[0];
                version = ExeVersion.Find(original);
                if (version == null)
                    throw new InvalidDataException("The trainer does not recognise this gorky17.exe. Another program may have changed it.\n"
                        + "Repair or verify the game in GOG or Steam, then try again. Nothing was applied.\n\n"
                        + "If that does not help, please report this:\n" + Describe(original));
                return version;
            }
        }

        // Tells builds apart in a report
        private static string Describe(byte[] exe)
        {
            using (SHA256 sha = SHA256.Create())
                return exe.Length.ToString(CultureInfo.InvariantCulture) + " bytes, " + BitConverter.ToString(sha.ComputeHash(exe), 0, 8).Replace("-", "");
        }

        public void Write(int address, byte[] code)
        {
            writes.Add(address - ExeVersion.ImageBase, code);
        }

        public List<ExePatch> Patches()
        {
            var result = new List<ExePatch>();
            if (writes.Count == 0) return result;
            foreach (var w in writes)
            {
                var old = new byte[w.Value.Length];
                Array.Copy(original, w.Key, old, 0, old.Length);
                result.Add(new ExePatch { Offset = w.Key, Old = old, New = w.Value });
            }
            return result;
        }
    }
}
