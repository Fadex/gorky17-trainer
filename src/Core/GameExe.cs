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

    // A build of the game. All have the same code in the places the trainer changes, but at other addresses.
    internal sealed class ExeVersion
    {
        public string Hash;         // SHA-256 of the original file
        public int Stun, Freeze;    // code that sets the turns lost
        public int EnemyPhase;      // variable: not 0 while the enemies move
        public int ClassShift;      // how far the weapons' recharge times are from those in the GOG version
        public int ImmunityFill;    // the routine that fills the immunity table when the game starts
        public int ImmunityTable;
        public int AfterLoad;       // the jump after the table was read from a save

        public static readonly ExeVersion[] All =
        {
            new ExeVersion      // GOG, October 1999
            {
                Hash = "1438DBD1CB0DA4BBE086F71446CFD92064BA1628238F519810E72227BE0749DD",
                Stun = 0x490359, Freeze = 0x4901F9, EnemyPhase = 0x6C4E88, ClassShift = 0,
                ImmunityFill = 0x4C91C0, ImmunityTable = 0x6D2070, AfterLoad = 0x472647
            },
            new ExeVersion      // Steam, a week older; also in versions\alternative2
            {
                Hash = "E046D71071CAA614D7050BF91138F4CA976CD0E817325981F5DB7284D2CB6240",
                Stun = 0x490259, Freeze = 0x4900F9, EnemyPhase = 0x62ED98, ClassShift = -0x1A0,
                ImmunityFill = 0x4C9020, ImmunityTable = 0x63BF80, AfterLoad = 0x472537
            },
            new ExeVersion      // Steam, versions\alternative1, March 2000
            {
                Hash = "F9513805B6DEFA123260067AAF8C629A238B4934226A10C1CC856965B55952CF",
                Stun = 0x490389, Freeze = 0x490229, EnemyPhase = 0x6C4E88, ClassShift = 0x30,
                ImmunityFill = 0x4C91F0, ImmunityTable = 0x6D2070, AfterLoad = 0x472647
            }
        };
    }

    // Collects code changes by address and turns them into patches of the game's program file.
    internal sealed class GameExe
    {
        public const string FileName = "gorky17.exe";

        private const int ImageBase = 0x400000;     // in the code section, file offset = address - image base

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
                using (SHA256 sha = SHA256.Create())
                {
                    string hash = BitConverter.ToString(sha.ComputeHash(original)).Replace("-", "");
                    version = Array.Find(ExeVersion.All, v => v.Hash == hash);
                }
                if (version == null)
                    throw new InvalidDataException("This gorky17.exe is not a GOG or Steam version the trainer knows.\n"
                        + "Shorter stun or freeze, immunities, lowered armor and weapon recharge cannot be used with it. Nothing was applied.");
                return version;
            }
        }

        public void Write(int address, byte[] code)
        {
            writes.Add(address - ImageBase, code);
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
