using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace Gorky17Trainer
{
    // What an item in a chest becomes.
    internal struct LootChoice
    {
        public readonly string Class;   // e.g. cw_chaingun.s
        public readonly int Count;      // rounds; 0 = the standard clip, or not ammunition

        public LootChoice(string cls, int count) { Class = cls; Count = count; }
    }

    // A monster that joins a battle later on, walking in a straight line from outside the battlefield.
    internal sealed class Reinforcement
    {
        public string Level, Monster;
        public int Turn, FromX, FromY, X, Y;
    }

    // The player's choices. Only differences from the original game are stored.
    // The same text lines are used for saved profiles and for the applied-settings manifest.
    internal sealed class Profile
    {
        public const string Extension = ".g17profile";

        public int HealthPercent;
        public int HealthStep = 5;
        public int DamagePercent;
        public int DamageStep = 5;
        public bool ShortStun;      // enemies lose one turn to a stun instead of two
        public bool ShortFreeze;    // the same for freezing

        // Individual values of enemies, attacks and weapons: "<script file>|<key>".
        public readonly Dictionary<string, int> Values = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        // Keys are "<ally file>|<stat>", "<ally file>|<item class>" and "<ally file>|<number of the weapon's name>".
        public readonly Dictionary<string, int> Stats = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        public readonly Dictionary<string, int> Items = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

        public readonly Dictionary<string, int> Skills = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

        // Changed chest items, by the item's id.
        public readonly Dictionary<string, LootChoice> Loot = new Dictionary<string, LootChoice>(StringComparer.OrdinalIgnoreCase);
        // Stacks on top of a chest's own contents. Keys are "<level>|<chest file>".
        public readonly Dictionary<string, LootChoice> ExtraLoot = new Dictionary<string, LootChoice>(StringComparer.OrdinalIgnoreCase);

        // Items added to a stack of the same kind, by the id of its first item.
        public readonly Dictionary<string, int> MoreLoot = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

        // Battles. Keys are "<battle>|<fighter>".
        public readonly Dictionary<string, string> Monsters = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        public readonly Dictionary<string, int> Arrivals = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        public readonly List<Reinforcement> Reinforcements = new List<Reinforcement>();

        // Options of the Setup page for the next run, in the order SetupTab uses; null = not known. They change nothing in the game.
        public int[] Options;

        public int Seed;            // of the last "New run"; 0 = none. Only for display, the results are stored above.

        public static string Key(string owner, string what)
        {
            return owner + "|" + what;
        }

        // What the trainer suggests while the game is unchanged
        public static Profile Suggested()
        {
            Difficulty usual = Difficulty.All[Difficulty.Usual];
            var profile = new Profile
            {
                HealthPercent = usual.Percent, DamagePercent = usual.Percent,
                ShortStun = usual.ShortStun, ShortFreeze = usual.ShortFreeze
            };
            profile.Values[Key(ItemFeature.GasAntidotes, ItemFeature.Cures)] = 1;
            return profile;
        }

        public bool IsOriginal
        {
            get
            {
                return HealthPercent == 0 && DamagePercent == 0 && !ShortStun && !ShortFreeze
                    && Values.Count == 0 && Stats.Count == 0 && Items.Count == 0 && Skills.Count == 0
                    && Loot.Count == 0 && ExtraLoot.Count == 0 && MoreLoot.Count == 0
                    && Monsters.Count == 0 && Arrivals.Count == 0 && Reinforcements.Count == 0;
            }
        }

        public IEnumerable<string> ToLines()
        {
            yield return "health|" + HealthPercent + "|" + HealthStep;
            yield return "damage|" + DamagePercent + "|" + DamageStep;
            if (ShortStun) yield return "shortstun|1";
            if (ShortFreeze) yield return "shortfreeze|1";
            foreach (var p in Values) yield return "set|" + p.Key + "|" + p.Value;
            foreach (var p in Stats) yield return "stat|" + p.Key + "|" + p.Value;
            foreach (var p in Items) yield return "item|" + p.Key + "|" + p.Value;
            foreach (var p in Skills) yield return "skill|" + p.Key + "|" + p.Value;
            foreach (var p in Loot) yield return "loot|" + p.Key + "|" + p.Value.Class + "|" + p.Value.Count;
            foreach (var p in ExtraLoot) yield return "extraloot|" + p.Key + "|" + p.Value.Class + "|" + p.Value.Count;
            foreach (var p in MoreLoot) yield return "moreloot|" + p.Key + "|" + p.Value;
            foreach (var p in Monsters) yield return "monster|" + p.Key + "|" + p.Value;
            foreach (var p in Arrivals) yield return "arrival|" + p.Key + "|" + p.Value;
            foreach (var r in Reinforcements)
                yield return string.Join("|", new object[] { "reinforcement", r.Level, r.Monster, r.Turn, r.FromX, r.FromY, r.X, r.Y });
            if (Options != null) yield return "options|" + string.Join("|", Options);
            if (Seed != 0) yield return "seed|" + Seed;
        }

        // Returns false if the line is not a profile setting.
        public bool ReadLine(string[] p)
        {
            if (p[0] == "health") { HealthPercent = Number(p[1]); if (p.Length > 2) HealthStep = Number(p[2]); }
            else if (p[0] == "damage") { DamagePercent = Number(p[1]); DamageStep = Number(p[2]); }
            else if (p[0] == "shortstun") ShortStun = Number(p[1]) != 0;
            else if (p[0] == "shortfreeze") ShortFreeze = Number(p[1]) != 0;
            else if (p[0] == "set") Values[Key(p[1], p[2])] = Number(p[3]);
            else if (p[0] == "stat") Stats[Key(p[1], p[2])] = Number(p[3]);
            else if (p[0] == "item") Items[Key(p[1], p[2])] = Number(p[3]);
            else if (p[0] == "skill") Skills[Key(p[1], p[2])] = Number(p[3]);
            else if (p[0] == "loot") Loot[p[1]] = new LootChoice(p[2], Number(p[3]));
            else if (p[0] == "extraloot") ExtraLoot[Key(p[1], p[2])] = new LootChoice(p[3], Number(p[4]));
            else if (p[0] == "moreloot") MoreLoot[p[1]] = Number(p[2]);
            else if (p[0] == "monster") Monsters[Key(p[1], p[2])] = p[3];
            else if (p[0] == "arrival") Arrivals[Key(p[1], p[2])] = Number(p[3]);
            else if (p[0] == "reinforcement")
                Reinforcements.Add(new Reinforcement
                {
                    Level = p[1], Monster = p[2], Turn = Number(p[3]),
                    FromX = Number(p[4]), FromY = Number(p[5]), X = Number(p[6]), Y = Number(p[7])
                });
            else if (p[0] == "options") Options = Array.ConvertAll(new List<string>(p).GetRange(1, p.Length - 1).ToArray(), Number);
            else if (p[0] == "seed") Seed = Number(p[1]);
            else return false;
            return true;
        }

        public void Save(string path)
        {
            var lines = new List<string> { "# Gorky 17 Trainer profile" };
            lines.AddRange(ToLines());
            File.WriteAllLines(path, lines.ToArray());
        }

        public static Profile Load(string path)
        {
            var profile = new Profile();
            foreach (string line in File.ReadAllLines(path))
            {
                if (line.Trim().Length == 0 || line.StartsWith("#")) continue;
                bool known;
                try { known = profile.ReadLine(line.Split('|')); }
                catch (Exception ex) { throw new InvalidDataException("Bad line in profile: " + line, ex); }
                if (!known) throw new InvalidDataException("Not a trainer profile. Unknown line: " + line);
            }
            return profile;
        }

        private static int Number(string s)
        {
            int n = int.Parse(s, CultureInfo.InvariantCulture);
            if (n < -90 || n > 99999) throw new InvalidDataException("Value out of range: " + s);
            return n;
        }

        // Scales by a percentage and rounds to the nearest multiple of step (halves go up).
        // A positive value never drops below one step; zero stays zero.
        public static int Scale(int value, int percent, int step)
        {
            if (percent == 0 || value <= 0) return value;
            long hundredths = (long)value * (100 + percent);    // exact integer math
            long rounded = (hundredths + 50L * step) / (100L * step) * step;
            return (int)Math.Max(step, rounded);
        }
    }
}
