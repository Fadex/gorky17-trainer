using System;
using System.Collections.Generic;

namespace Gorky17Trainer
{
    // What an enemy's attack does besides its damage. gorky17.exe has this built in per attack (reach, squares hit, effect);
    // the scripts do not tell.
    internal static class AttackInfo
    {
        private const string Ranged = "r", Area = "a", Twice = "2", Stun = "s", Gas = "g", Freeze = "f", Fuel = "u", Electric = "e", Energy = "n";

        // The attack's script without wp_ and the extension, its marks, anything special. Others only hit whoever stands next to them.
        // Area: three or more squares at once. Two squares side by side are only a wide monster's normal attack.
        private static readonly string[,] Table =
        {
            { "c_kozov", "r", "" }, { "c_lamare", "r", "" }, { "c_nato", "r", "" }, { "c_nato_cpt", "rn", "Only the captain has it." }, { "c_specnaz", "r", "" },
            { "cripple", "r2", "It acts twice per turn." }, { "fanglong", "ra", "" }, { "fatmanlong", "r", "" }, { "garcialong", "r", "" },
            { "grandma_mad", "r", "Reaches the whole battlefield." }, { "guard1", "", "With either arm." }, { "guard2", "rs", "" },
            { "harvester", "a", "" }, { "headnail", "2", "" }, { "hornet", "u", "" }, { "incubus", "ra2", "It acts twice per turn." }, { "invisibleattack", "g", "" },
            { "jetelmer_long", "ra2", "" }, { "jetelmer_short", "2", "" }, { "lucylong", "r", "" }, { "medusalong", "ae", "" }, { "medusashort", "s", "" },
            { "messiahleft", "a", "With either arm. An obstacle in front of one stops only that one." }, { "needle", "s", "" }, { "puppet", "r", "" }, { "reverendinsect", "f", "" },
            { "schizo1", "rs", "Uses two different attacks per turn." }, { "schizo2", "rag", "Uses two different attacks per turn." },
            { "schizo3", "r", "Uses two different attacks per turn." }, { "sisterofmercy", "ra", "" }, { "smokeridergun", "ra", "" }, { "squeaker", "ra", "" },
            { "stingerlong", "ras", "Does no damage." }
        };

        // Mark, its icon (see Pictogram), its name, the text for the mouse over it. In the order they are shown.
        private static readonly object[][] Marks =
        {
            new object[] { Ranged, Pictogram.Ranged, "ranged", "Ranged" },
            new object[] { Area, Pictogram.Area, "area", "Area of effect" },
            new object[] { Twice, Pictogram.Twice, "x2", "Hits twice" },
            new object[] { Stun, 7, "stun", "Stuns, like the tranquilizer" },
            new object[] { Gas, 8, "gas", "Poisons with gas" },
            new object[] { Freeze, 6, "freeze", "Freezes" },
            new object[] { Fuel, Pictogram.Fuel, "fuel", "Soaks in fuel, which fire then lights" },
            new object[] { Electric, 3, "electric", "Electric" },
            new object[] { Energy, 5, "energy", "Energy" }
        };

        // The Guard and the Messiah have a weapon for each arm, with the same damage and effect. They count as one attack,
        // and both follow the setting of the first.
        private static readonly string[,] SecondArms = { { "wp_guard3.ss", "wp_guard1.ss" }, { "wp_messiahright.ss", "wp_messiahleft.ss" } };

        // The script whose setting counts for this one
        public static string First(string file)
        {
            for (int i = 0; i < SecondArms.GetLength(0); i++)
                if (file.Equals(SecondArms[i, 0], StringComparison.OrdinalIgnoreCase)) return SecondArms[i, 1];
            return file;
        }

        private static int Find(Entity attack)
        {
            string kind = EnemyFeature.Kind(attack.File);
            for (int i = 0; i < Table.GetLength(0); i++) if (kind.Equals(Table[i, 0], StringComparison.OrdinalIgnoreCase)) return i;
            return -1;
        }

        public static bool IsRanged(Entity attack)
        {
            int i = Find(attack);
            return i >= 0 && Table[i, 1].Contains(Ranged);
        }

        private static List<object[]> Of(Entity attack)
        {
            int at = Find(attack);
            string marks = at < 0 ? "" : Table[at, 1];
            var result = new List<object[]>();
            if (!IsRanged(attack)) result.Add(new object[] { "", Pictogram.Melee, "melee", "Melee" });
            foreach (object[] mark in Marks) if (marks.Contains((string)mark[0])) result.Add(mark);
            return result;
        }

        public static int[] Icons(Entity attack) { return Of(attack).ConvertAll(m => (int)m[1]).ToArray(); }

        // For a game without pictures
        public static string Words(Entity attack) { return string.Join(", ", Of(attack).ConvertAll(m => (string)m[2]).ToArray()); }

        public static string Note(Entity attack)
        {
            List<string> lines = Of(attack).ConvertAll(m => (string)m[3]);
            int at = Find(attack);
            if (at >= 0 && Table[at, 2] != "") lines.Add(Table[at, 2]);
            return string.Join("\n", lines.ToArray());
        }
    }
}
