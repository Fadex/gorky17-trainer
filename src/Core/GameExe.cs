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

    // Collects code changes by address and turns them into patches of the one known version of the game.
    internal sealed class GameExe
    {
        public const string FileName = "gorky17.exe";

        private const string KnownVersion = "1438DBD1CB0DA4BBE086F71446CFD92064BA1628238F519810E72227BE0749DD";
        private const int ImageBase = 0x400000;     // in the code section, file offset = address - image base

        private readonly SortedDictionary<int, byte[]> writes = new SortedDictionary<int, byte[]>();

        public void Write(int address, byte[] code)
        {
            writes.Add(address - ImageBase, code);
        }

        public List<ExePatch> Patches(string gameDir)
        {
            var result = new List<ExePatch>();
            if (writes.Count == 0) return result;
            string path = Path.Combine(gameDir, FileName);
            byte[] exe = File.Exists(path) ? File.ReadAllBytes(path) : new byte[0];
            using (SHA256 sha = SHA256.Create())
                if (BitConverter.ToString(sha.ComputeHash(exe)).Replace("-", "") != KnownVersion)
                    throw new InvalidDataException("This gorky17.exe is not the GOG version the trainer knows.\n"
                        + "Shorter stun or freeze, immunities, lowered armor and weapon recharge cannot be used with it. Nothing was applied.");
            foreach (var w in writes)
            {
                var old = new byte[w.Value.Length];
                Array.Copy(exe, w.Key, old, 0, old.Length);
                result.Add(new ExePatch { Offset = w.Key, Old = old, New = w.Value });
            }
            return result;
        }
    }
}
