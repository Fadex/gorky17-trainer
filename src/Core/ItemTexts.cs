using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace Gorky17Trainer
{
    // The game's descriptions of its items, from dat\common\lang.dat, in whatever language the user's copy has.
    // Like the pictures they are not part of the trainer, and one that is missing or cannot be read is "".
    internal sealed class ItemTexts
    {
        private const int CrazyTablets = 1042;      // only "Unknown item"
        private const int LanguageLine = 950;       // of string.tab: 0 English, 2 Polish, 5 Czech or Russian, 9 Hungarian

        private readonly string path;
        private Dictionary<int, string> texts;      // by the number of the item's name

        public ItemTexts(string gameDir) { path = Path.Combine(gameDir, @"dat\common\lang.dat"); }

        public string Of(ScriptFile item)
        {
            if (item == null) return "";
            if (texts == null)
            {
                texts = new Dictionary<int, string>();
                try { Read(); }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
                catch (ArgumentException) { }       // these two: not what the archive looks like
                catch (OverflowException) { }
            }
            string text;
            return texts.TryGetValue(ScriptText.Get(item.Original, "nameID") ?? -1, out text) ? text : "";
        }

        private void Read()
        {
            byte[] names = null, items = null;
            using (var s = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                foreach (Entry e in GameArchive.ReadTable(s))
                {
                    if (e.Offset + (long)e.Size > s.Length) continue;
                    if (e.Name.Equals("string.tab", StringComparison.OrdinalIgnoreCase)) names = GameArchive.ReadData(s, e.Offset, e.Size);
                    if (e.Name.Equals("items.inf", StringComparison.OrdinalIgnoreCase)) items = GameArchive.ReadData(s, e.Offset, e.Size);
                }
            if (items == null) return;

            // "ITEM_EXAMINE: number", then the lines of the text up to an empty one
            string all = CodePage(names, items).GetString(items);
            foreach (Match m in Regex.Matches(all, @"^ITEM_EXAMINE:[ \t]*(\d+)[^\n]*\n((?:[ \t]*[^\s#][^\n]*(?:\n|$))*)", RegexOptions.Multiline))
            {
                int number;
                if (int.TryParse(m.Groups[1].Value, NumberStyles.None, CultureInfo.InvariantCulture, out number) && number != CrazyTablets)
                    texts[number] = Regex.Replace(m.Groups[2].Value, @"\s+", " ").Trim();
            }
        }

        private static Encoding CodePage(byte[] names, byte[] items)
        {
            int latin = 0, other = 0;
            foreach (byte b in items)
            {
                if (b >= 'a' && b <= 'z') latin++;
                if (b >= 0xC0) other++;
            }
            if (other > latin) return Encoding.GetEncoding(1251);       // Cyrillic
            string language = names == null ? "" : Regex.Match(GameArchive.Text.GetString(names),
                "^" + LanguageLine + @"[ \t]*=[ \t]*(\d+)", RegexOptions.Multiline).Groups[1].Value;
            return Encoding.GetEncoding(language == "2" || language == "5" || language == "9" ? 1250 : 1252);
        }
    }
}
