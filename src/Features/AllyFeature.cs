using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace Gorky17Trainer
{
    internal sealed class StatInfo
    {
        public string Key, Label;
        public int Min, Max;
    }

    internal sealed class Ally
    {
        public string Id;       // file name of the .hro, e.g. ovitz.hro
        public string Name;
        public bool Starter;    // in the party from the start of a new game
        public ScriptFile File;
        public readonly Dictionary<string, int> Stats = new Dictionary<string, int>();   // original values
        public readonly Dictionary<string, int> Items = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        public bool HasInventory { get { return Items.Count > 0; } }
    }

    internal sealed class ItemType
    {
        public string Class;    // e.g. cw_pistol.s
        public string Name, Category;
        public int Max;
        public bool Obtainable;     // false for leftovers that never appear in the game
    }

    // Statistics and starting inventory of the friendly characters.
    internal sealed class AllyFeature : IFeature
    {
        public static readonly StatInfo[] StatList =
        {
            new StatInfo { Key = "max_hp", Label = "Health", Min = 1, Max = 9999 },
            new StatInfo { Key = "walk_range", Label = "Movement range", Min = 1, Max = 20 },
            new StatInfo { Key = "accuracy", Label = "Accuracy", Min = 0, Max = 200 },
            new StatInfo { Key = "luck", Label = "Luck", Min = 0, Max = 100 },
            new StatInfo { Key = "armor", Label = "Armor (0 L, 1 M, 2 H)", Min = 0, Max = 2 },
            new StatInfo { Key = "counterAttack", Label = "Counterattack", Min = 0, Max = 100 },
            new StatInfo { Key = "max_rage", Label = "Max rage", Min = 1, Max = 100 },
            new StatInfo { Key = "calmness", Label = "Calmness", Min = 0, Max = 100 }
        };

        private static readonly Regex ItemLine = new Regex(
            @"^(?<indent>[ \t]*)(?<call>Item|Weapon)_New\s*\(\s*""(?<id>[^""]+)""\s*,\s*""(?<cls>[^""]+)""\s*,\s*""(?<owner>[^""]+)""\s*(?:,\s*(?<count>\d+)\s*)?\)[ \t]*;[^\r\n]*(?:\r?\n)?",
            RegexOptions.Multiline);

        private static Regex StatLine(string key)
        {
            return new Regex(@"^([ \t]*" + key + @"[ \t]*=[ \t]*)(\d+)(?:\.\d+)?(?=[ \t]*;)", RegexOptions.Multiline);
        }

        private static int? Read(string text, string key)
        {
            Match m = StatLine(key).Match(text);
            return m.Success ? int.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture) : (int?)null;
        }

        // Not worth changing: they never fight on the player's side.
        private static readonly string[] Skipped = { "girl.hro", "kozov.hro" };
        // The monitors to protect in the museum: a target that cannot move or fight, so only its health matters.
        private const string Monitors = "03mm_monitor.hro";

        // Every .hro that defines its own health; scripted bystanders inheriting a class are skipped.
        public static List<Ally> Allies(GameData data)
        {
            var result = new List<Ally>();
            foreach (ScriptFile f in data.Files)
            {
                if (!f.Is(".hro") || Read(f.Original, "max_hp") == null || Array.IndexOf(Skipped, f.FileName.ToLowerInvariant()) >= 0) continue;
                var ally = new Ally
                {
                    Id = f.FileName,
                    Name = DisplayName(f.FileName),
                    Starter = f.Name.StartsWith(@"gamestart\", StringComparison.OrdinalIgnoreCase),
                    File = f
                };
                foreach (StatInfo stat in StatList)
                {
                    if (stat.Key != "max_hp" && f.Is(Monitors)) continue;
                    int? value = Read(f.Original, stat.Key);
                    if (value != null) ally.Stats[stat.Key] = value.Value;
                }
                foreach (Match m in ItemLine.Matches(f.Original))
                {
                    string cls = m.Groups["cls"].Value;
                    int count;
                    ally.Items.TryGetValue(cls, out count);
                    ally.Items[cls] = count + (m.Groups["count"].Success
                        ? int.Parse(m.Groups["count"].Value, CultureInfo.InvariantCulture) : 1);
                }
                result.Add(ally);
            }
            result.Sort((a, b) => a.Starter != b.Starter ? (a.Starter ? -1 : 1) : string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase));
            return result;
        }

        public static List<ItemType> Catalogue(GameData data)
        {
            var result = new List<ItemType>();
            HashSet<string> obtainable = Loot.Obtainable(data);
            foreach (string file in data.ClassNames)
            {
                string prefix = file.Length > 3 ? file.Substring(0, 3).ToLowerInvariant() : "";
                string category = prefix == "cw_" ? "Weapon" : prefix == "ca_" ? "Ammo" : prefix == "ci_" ? "Item" : null;
                if (category == null || !file.EndsWith(".s", StringComparison.OrdinalIgnoreCase)) continue;
                result.Add(new ItemType
                {
                    Class = file,
                    Name = ItemName(file.Substring(3, file.Length - 5)),
                    Category = category,
                    Obtainable = obtainable.Contains(file),
                    Max = prefix == "ca_" ? 999 : 20     // a weapon can be there several times, e.g. grenades
                });
            }
            result.Sort((a, b) => a.Category != b.Category
                ? string.Compare(b.Category, a.Category, StringComparison.Ordinal)   // Weapon, Item, Ammo
                : string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase));
            return result;
        }

        public void Apply(GameData data, Profile profile)
        {
            foreach (Ally ally in Allies(data))
            {
                ApplyStats(ally, profile);
                if (ally.HasInventory) ApplyItems(ally, profile);
            }
        }

        private static void ApplyStats(Ally ally, Profile profile)
        {
            foreach (var original in ally.Stats)
            {
                int wanted;
                if (!profile.Stats.TryGetValue(Profile.Key(ally.Id, original.Key), out wanted)) continue;
                ally.File.Text = SetStat(ally.File.Text, original.Key, wanted);

                // Some allies start wounded: keep the same share of their health.
                int? hp = Read(ally.File.Original, "hp");
                if (original.Key == "max_hp" && hp != null && original.Value > 0)
                    ally.File.Text = SetStat(ally.File.Text, "hp",
                        Math.Max(1, (int)Math.Round((double)wanted * hp.Value / original.Value)));
            }
        }

        private static string SetStat(string text, string key, int value)
        {
            return StatLine(key).Replace(text, m => m.Groups[1].Value + value.ToString(CultureInfo.InvariantCulture));
        }

        private static void ApplyItems(Ally ally, Profile profile)
        {
            var wanted = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            string prefixKey = Profile.Key(ally.Id, "");
            foreach (var p in profile.Items)
                if (p.Key.StartsWith(prefixKey, StringComparison.OrdinalIgnoreCase))
                    wanted[p.Key.Substring(prefixKey.Length)] = p.Value;
            if (wanted.Count == 0) return;

            string text = ally.File.Text;
            MatchCollection lines = ItemLine.Matches(text);
            string owner = lines[0].Groups["owner"].Value;
            string indent = lines[0].Groups["indent"].Value;
            string idPrefix = lines[0].Groups["id"].Value.Split('_')[0];

            var kept = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            var result = new StringBuilder();
            int copied = 0, insertAt = 0;
            foreach (Match m in lines)
            {
                result.Append(text, copied, m.Index - copied);
                copied = m.Index + m.Length;
                string cls = m.Groups["cls"].Value, line = m.Value;
                int count;
                if (wanted.TryGetValue(cls, out count))
                {
                    int have;
                    kept.TryGetValue(cls, out have);
                    if (m.Groups["count"].Success)
                    {
                        // ammunition: one line carries the whole amount
                        Group g = m.Groups["count"];
                        int at = g.Index - m.Index;
                        line = line.Substring(0, at) + (have == 0 ? count : 0) + line.Substring(at + g.Length);
                        kept[cls] = count + 1;
                    }
                    else if (have < count) kept[cls] = have + 1;
                    else line = "";
                }
                result.Append(line);
                insertAt = result.Length;
            }
            result.Append(text, copied, text.Length - copied);

            var added = new StringBuilder();
            int serial = 0;
            foreach (var p in wanted)
            {
                if (p.Value <= 0) continue;
                bool ammo = p.Key.StartsWith("ca_", StringComparison.OrdinalIgnoreCase);
                bool weapon = p.Key.StartsWith("cw_", StringComparison.OrdinalIgnoreCase);
                int have;
                kept.TryGetValue(p.Key, out have);
                if (ammo && have > 0) continue;
                for (int i = have; i < (ammo ? 1 : p.Value); i++)
                {
                    added.Append(indent).Append(weapon ? "Weapon_New" : "Item_New")
                        .Append("(\"").Append(idPrefix).Append("_tr").Append(++serial)
                        .Append("\", \"").Append(p.Key).Append("\", \"").Append(owner).Append('"');
                    if (ammo) added.Append(", ").Append(p.Value);
                    added.Append(");\r\n");
                }
            }
            result.Insert(insertAt, added.ToString());
            ally.File.Text = result.ToString();
        }

        private static string DisplayName(string file)
        {
            switch (file.ToLowerInvariant())
            {
                case "bt.hro": return "Dobrovsky";
                case "macfadden.hro": return "MacFadden";
                case Monitors: return "Monitors (museum)";
                default: return Features.PrettyName(file);
            }
        }

        // Some file names differ from the name in the game or contain typos; show proper names.
        internal static string ItemName(string n)
        {
            switch (n.ToLowerInvariant())
            {
                case "riffle": return "Rifle";
                case "riffleammo": return "Rifle ammo";
                case "pistolammo": return "Pistol ammo";
                case "revolverammo": return "Revolver ammo";
                case "chaingun": return "Uzi";
                case "chaingun_ammo": return "Uzi ammo";
                case "bomb_stun": return "Stun grenade";
                case "knife_throwing": return "Throwing knife";
                case "actracting_device": return "Attracting device";
                case "stilleto": return "Stiletto";
                case "kduster": return "Knuckle duster";
                case "lighting_strike": return "Lightning strike";
                default: return Features.PrettyName(n);
            }
        }
    }
}
