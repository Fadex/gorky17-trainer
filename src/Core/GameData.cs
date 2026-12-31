using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;

namespace Gorky17Trainer
{
    // One script inside one of the game's archives. Features edit Text; the patcher writes what changed.
    internal sealed class ScriptFile
    {
        public string Archive;      // path relative to the game folder
        public int Index;
        public uint Offset, Size;   // location of the original data
        public string Name;         // entry name, e.g. classes\ft_garcia.ss
        public string Original;
        public string Text;
        public bool Added, Removed; // a file the original archive does not have, or one to be taken out

        public string FileName { get { return Name.Substring(Name.LastIndexOf('\\') + 1); } }
        public bool Is(string extension) { return Name.EndsWith(extension, StringComparison.OrdinalIgnoreCase); }
    }

    // All editable scripts, always with their ORIGINAL contents, even while the game is patched.
    internal sealed class GameData
    {
        public const string CommonArchive = @"dat\common\other.dat";

        private static readonly string[] Extensions = { ".s", ".ss", ".ftr", ".mtm", ".hro", ".wpn", ".itm", ".obs_i", ".are", ".lev", ".cm" };

        public static readonly Regex Include = new Regex(
            @"^[ \t]*#include[ \t]+(?:classes\\)?(\w+\.ss?)\b[^\r\n]*", RegexOptions.IgnoreCase | RegexOptions.Multiline);

        public readonly List<ScriptFile> Files = new List<ScriptFile>();
        public readonly Sprites Pictures;
        public readonly ItemTexts Texts;
        public readonly GameExe Exe;                                    // code changes, for what scripts cannot do
        public readonly OpenGorkyExe OpenGorky;                         // the same for OpenGorky; null if it is not used
        public readonly List<string> ClassNames = new List<string>();   // every file name under classes\

        private readonly Dictionary<string, ScriptFile> classes =
            new Dictionary<string, ScriptFile>(StringComparer.OrdinalIgnoreCase);

        private GameData(string gameDir)
        {
            Pictures = new Sprites(gameDir);
            Texts = new ItemTexts(gameDir);
            Exe = new GameExe(gameDir);
            string openGorky = GameFolders.OpenGorky(gameDir);
            if (openGorky != null && File.Exists(openGorky)) OpenGorky = new OpenGorkyExe(openGorky);
        }

        public ScriptFile Class(string fileName)
        {
            ScriptFile f;
            return classes.TryGetValue(fileName, out f) ? f : null;
        }

        public void Add(string archive, string name, string text)
        {
            Files.Add(new ScriptFile { Archive = archive, Index = -1, Name = name, Original = "", Text = text, Added = true });
        }

        public static GameData Load(string gameDir, Manifest applied)
        {
            var data = new GameData(gameDir);
            foreach (string archive in Archives(gameDir))
            {
                using (var file = new FileStream(Path.Combine(gameDir, archive), FileMode.Open, FileAccess.Read, FileShare.Read))
                {
                    Stream s = applied == null ? file : applied.OriginalOf(archive, file);
                    foreach (Entry e in GameArchive.ReadTable(s))
                    {
                        bool isClass = archive.Equals(CommonArchive, StringComparison.OrdinalIgnoreCase)
                            && e.Name.StartsWith(@"classes\", StringComparison.OrdinalIgnoreCase);
                        if (isClass) data.ClassNames.Add(e.Name.Substring(8));
                        if (!Array.Exists(Extensions, x => e.Name.EndsWith(x, StringComparison.OrdinalIgnoreCase))) continue;

                        uint offset = e.Offset, size = e.Size;
                        if (applied != null) applied.FindOriginal(archive, e.Index, ref offset, ref size);
                        string text = GameArchive.Text.GetString(GameArchive.ReadData(s, offset, size));
                        var script = new ScriptFile
                        {
                            Archive = archive,
                            Index = e.Index,
                            Offset = offset,
                            Size = size,
                            Name = e.Name,
                            Original = text,
                            Text = text
                        };
                        data.Files.Add(script);
                        if (isClass) data.classes[script.FileName] = script;
                    }
                }
            }
            return data;
        }

        private static IEnumerable<string> Archives(string gameDir)
        {
            foreach (string dir in Directory.GetDirectories(Path.Combine(gameDir, "dat")))
            {
                string relative = Path.Combine("dat", Path.GetFileName(dir), "other.dat");
                if (File.Exists(Path.Combine(gameDir, relative))) yield return relative;
            }
        }
    }
}
