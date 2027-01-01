using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;

namespace Gorky17Trainer
{
    // Reads and writes "key = number;" assignments in a game script. Commented lines are ignored.
    internal static class ScriptText
    {
        private static readonly Dictionary<string, Regex> Lines = new Dictionary<string, Regex>();

        private static Regex Line(string key)
        {
            Regex line;
            if (!Lines.TryGetValue(key, out line)) Lines[key] = line = new Regex(@"^([ \t]*" + key + @"[ \t]*=[ \t]*)(\d+)(?:\.\d+)?(?=[ \t]*;)", RegexOptions.Multiline);
            return line;
        }

        // The game runs top to bottom, so the last assignment wins. Null if the key is not set.
        public static int? Get(string text, string key)
        {
            if (text.IndexOf(key, StringComparison.Ordinal) < 0) return null;       // much quicker
            MatchCollection found = Line(key).Matches(text);
            return found.Count == 0 ? (int?)null
                : int.Parse(found[found.Count - 1].Groups[2].Value, CultureInfo.InvariantCulture);
        }

        // Changes every assignment of key. If there is none, adds one after the anchor key's line.
        public static string Set(string text, string key, int value, string anchor)
        {
            Regex line = Line(key);
            string number = value.ToString(CultureInfo.InvariantCulture);
            if (line.IsMatch(text)) return line.Replace(text, m => m.Groups[1].Value + number);

            MatchCollection at = Line(anchor).Matches(text);
            if (at.Count == 0) return text;
            Match last = at[at.Count - 1];
            int end = text.IndexOf(';', last.Index + last.Length) + 1;
            return text.Insert(end, "\r\n    " + key + " = " + number + ";");
        }
    }
}
