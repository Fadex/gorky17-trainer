using System;
using System.Drawing;
using System.Text.RegularExpressions;

namespace Gorky17Trainer
{
    // The monsters' names and pictures as in the game. The pictures are those of its victory screen.
    internal static class Bestiary
    {
        // Start of the names of a monster's scripts, its name, its icon. A longer start goes before a shorter one.
        private static readonly string[,] Kinds =
        {
            { "cripple", "Cripple", "cripple" }, { "cutterpill", "Cutter Pill", "cutterpil" }, { "fang", "Fang", "fang" },
            { "fatman", "Fatman", "fatman" }, { "garcia", "Garcia", "garcia" }, { "grandma_child", "Grandma Child", "wnuczek" },
            { "grandma", "Grandma", "grandma" }, { "guard", "Guard", "guard" }, { "harvester", "Harvester", "harvester" },
            { "headnail", "Headnail", "headnail" }, { "hornet", "Hornet", "hornet" }, { "hound", "Hound", "hound" },
            { "incubus", "Incubus", "incubus" }, { "invisible", "Invisible", "invisible" }, { "jetelmer", "Jet Elmer", "jet elmer" },
            { "judge_child", "Judge Child", "judgeslave" }, { "judge", "Judge", "judge" }, { "lilith", "Lilith", "lillith" },
            { "lucy", "Lucy", "lucy" }, { "medusa", "Medusa", "medusa_rap" }, { "messiah", "Messiah", "messiah" },
            { "needle", "Needle", "needle" }, { "paingod", "Pain God", "paingod" }, { "puppet", "Puppet", "puppet" },
            { "rc28", "RC28", "rc28" }, { "reverendinsect", "Reverend Insect", "reverend insect" }, { "schizo", "Schizo", "schizo family" },
            { "siner", "Siner", "sinner" }, { "sisterofmercy", "Sister of Mercy", "sister of mercy" }, { "smokerider", "Smokerider", "smoke" },
            { "sphinx", "Sphinx", "sphinks" }, { "squeaker", "Squeaker", "squeaker" }, { "stinger", "Stinger", "stinger" },
            { "child", "Child", "child" }, { "c_kozov", "Kozov (soldier)", "kozow_rap" }, { "c_lamare", "Lamare (soldier)", "lamare" },
            { "c_nato_cpt", "Nato captain (soldier)", "nato_capitan_rap" }, { "c_nato", "Nato (soldier)", "nato_soldier_rap" },
            { "c_specnaz", "Specnaz (soldier)", "specnaz_rap" }
        };

        private static int Find(string kind)
        {
            for (int i = 0; i < Kinds.GetLength(0); i++)
                if (kind.StartsWith(Kinds[i, 0], StringComparison.OrdinalIgnoreCase)) return i;
            return -1;
        }

        // kind: the name of a script without ft_ or wp_ and the extension, e.g. fanglong or guard2
        public static string Name(string kind)
        {
            int i = Find(kind);
            if (i < 0) return Features.PrettyName(kind);
            string variant = kind.Substring(Kinds[i, 0].Length).Trim('_').ToLowerInvariant();
            if (variant == "" || variant == "attack" || variant == "gun") return Kinds[i, 1];
            return Kinds[i, 1] + (Regex.IsMatch(variant, @"^\d+$") ? " " + variant : " (" + variant + ")");
        }

        public static Bitmap Picture(Sprites pictures, string kind, Size room)
        {
            int i = Find(kind);
            return i < 0 ? null : pictures.Small(@"icons\" + Kinds[i, 2] + ".spr", 0, room);
        }
    }
}
