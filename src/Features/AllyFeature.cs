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
        public readonly Dictionary<string, int> Skills = new Dictionary<string, int>();     // by the number of the weapon's name
        public bool HasInventory { get { return Items.Count > 0; } }
    }

    internal sealed class ItemType
    {
        public string Class;    // e.g. cw_pistol.s
        public ScriptFile Script;
        public string Name, Category;
        public int Max;
        public bool Obtainable;     // false for leftovers that never appear in the game
        public string Picture = ""; // name of its icon in the game's sprites
        public string Ammo;         // class of what a gun is loaded with, null if nothing
        public int Step = 1;        // how many to add at once
        public int Supply;          // of ammunition: how much a gun brings along
        public int Shelf;           // which of the Shelves it belongs to
        public int Group;           // similar items on a shelf
        public string Skill;        // what the game knows the skill with a weapon by, null if skill makes no difference
        public static readonly string[] Shelves = { "Guns and ammo", "Melee and thrown", "Healing and armor" };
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

        // A hero does (50 + 5 x level)% of a weapon's damage and gets better at it with use. No line means level 1.
        public const int TopSkill = 10;
        private static readonly Regex SkillLine = new Regex(
            @"^(?<start>[ \t]*FighterSetWeaponSkillLevel\s*\(\s*""[^""]+""\s*,\s*(?<weapon>\d+)\s*,\s*)(?<level>\d+)(?=\s*\))",
            RegexOptions.Multiline);

        // The shelves in order, similar things together
        private static readonly string[][] Groups =
        {
            new[] { "cw_pistol.s", "cw_riffle.s", "cw_chaingun.s", "cw_shotgun.s", "cw_dartgun.s", "cw_napalm_launcher.s", "cw_rocket_launcher.s" },
            new[] { "cw_shocker.s", "cw_nitrogen_thrower.s", "cw_flame_thrower.s", "cw_blaster.s", "cw_ion_rifle.s" },
            new[] { "ca_pistolammo.s", "ca_riffleammo.s", "ca_chaingun_ammo.s", "ca_shotgun_ammo.s", "ca_darts.s", "ca_napalm.s", "ca_rockets.s" },
            new[] { "cw_bayonet.s", "cw_crowbar.s", "cw_baseball.s", "cw_axe.s" },
            new[] { "cw_matches.s", "cw_gasoline.s", "cw_vodka.s", "cw_molotov.s" },
            new[] { "cw_knife_throwing.s", "cw_grenade.s", "cw_bomb_stun.s", "cw_gas_grenade.s", "cw_time_bomb.s" },
            new[] { "cw_actracting_device.s", "cw_energy_beam.s", "cw_lighting_strike.s", "cw_missile.s" },
            new[] { "ci_painkiller.s", "ci_food.s", "ci_adhesive_tape.s", "ci_bandage.s", "ci_healing_ointment.s", "ci_ultrahealer.s" },
            new[] { "ci_crazy_tablets.s", "ci_drugs.s", "ci_unknown_drugs.s" },
            new[] { "ci_gas_antidotes.s", "ci_tranqualizing_antidotes.s" },
            new[] { "ci_vest.s", "ci_bullet_proof_vest.s", "ci_kevlar_vest.s" }
        };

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

        // The main heroes in the game's order, before all others. Hutchens joins last.
        private static readonly string[] Main = { "sullivan.hro", "ovitz.hro", "trantigne.hro" };

        private static int Rank(Ally ally)
        {
            int i = ally.Starter ? Array.IndexOf(Main, ally.Id.ToLowerInvariant()) : -1;
            return i >= 0 ? i : ally.Id.Equals("hutchens.hro", StringComparison.OrdinalIgnoreCase) ? Main.Length + 1 : Main.Length;
        }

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
                foreach (Match m in SkillLine.Matches(f.Original))
                    ally.Skills[m.Groups["weapon"].Value] = int.Parse(m.Groups["level"].Value, CultureInfo.InvariantCulture);
                result.Add(ally);
            }
            result.Sort((a, b) => Rank(a) != Rank(b) ? Rank(a) - Rank(b) : string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase));
            return result;
        }

        // The chest itself, and the key of the story
        private static readonly string[] NotCarried = { "ci_box.s", "ci_key.s" };

        internal static string Value(ScriptFile script, string key)
        {
            return Regex.Match(script.Original, @"^[ \t]*" + key + @"[ \t]*=[ \t]*(""[^""\r\n]*""|-?\d+)", RegexOptions.Multiline).Groups[1].Value;
        }

        public static List<ItemType> Catalogue(GameData data)
        {
            var result = new List<ItemType>();
            HashSet<string> obtainable = Loot.Obtainable(data);
            obtainable.ExceptWith(NotCarried);
            var numbers = new Dictionary<string, string>();     // of all ammunition, as guns refer to it
            foreach (string file in data.ClassNames)
                if (file.StartsWith("ca_", StringComparison.OrdinalIgnoreCase) && data.Class(file) != null)
                    numbers[Value(data.Class(file), "nameID")] = file;
            foreach (string file in data.ClassNames)
            {
                string prefix = file.Length > 3 ? file.Substring(0, 3).ToLowerInvariant() : "";
                string category = prefix == "cw_" ? "Weapon" : prefix == "ca_" ? "Ammo" : prefix == "ci_" ? "Item" : null;
                if (category == null || !file.EndsWith(".s", StringComparison.OrdinalIgnoreCase)) continue;
                ScriptFile script = data.Class(file);
                string ammo = null;
                int clip = 0;
                if (prefix == "cw_" && script != null) numbers.TryGetValue(Value(script, "ammoUsed"), out ammo);
                if (prefix == "ca_" && !LootRandomizer.Clips.TryGetValue(file, out clip)) clip = 6;
                result.Add(new ItemType
                {
                    Class = file,
                    Script = script,
                    Picture = script == null ? "" : Value(script, "spriteFile").Trim('"'),
                    Ammo = ammo,
                    Step = Math.Max(1, clip),
                    Supply = LootRandomizer.Bullets.ContainsKey(file) ? 2 * clip : clip,
                    Shelf = prefix == "ci_" ? 2 : prefix == "ca_" || ammo != null || WeaponFeature.Recharges(file) ? 0 : 1,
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

        // The same by group, for the shelves. Whatever is in none of the groups comes last.
        public static List<ItemType> Grouped(List<ItemType> catalogue)
        {
            var result = new List<ItemType>();
            for (int group = 0; group < Groups.Length; group++)
                foreach (string file in Groups[group])
                {
                    ItemType item = catalogue.Find(i => i.Class.Equals(file, StringComparison.OrdinalIgnoreCase));
                    if (item == null) continue;
                    item.Group = group;
                    result.Add(item);
                }
            foreach (ItemType item in catalogue)
                if (!result.Contains(item))
                {
                    item.Group = Groups.Length;
                    result.Add(item);
                }
            return result;
        }

        // The weapons whose damage follows the hero's skill, fists first.
        public static List<ItemType> Skilled(GameData data, List<ItemType> catalogue)
        {
            const int Least = 5;    // damage of what is not made to hurt
            var result = new List<ItemType>();
            foreach (Entity weapon in WeaponFeature.Weapons(data))
            {
                ItemType item = catalogue.Find(i => i.Class.Equals(weapon.Script.FileName, StringComparison.OrdinalIgnoreCase));
                bool fist = item == null;
                if (fist) item = new ItemType { Class = weapon.Script.FileName, Name = weapon.Name, Picture = "fist", Group = -1, Script = weapon.Script };
                string number = Value(weapon.Script, "nameID");
                if (number == "" || !ItemNotes.FollowsSkill(weapon.Script) || (weapon.Values["max_damage"] <= Least && !fist)) continue;
                item.Skill = number;
                result.Add(item);
            }
            result.Sort((a, b) => a == b ? 0 : a.Group == -1 ? -1 : b.Group == -1 ? 1 : catalogue.IndexOf(a) - catalogue.IndexOf(b));
            return result;
        }

        public void Apply(GameData data, Profile profile)
        {
            foreach (Ally ally in Allies(data))
            {
                ApplyStats(ally, profile);
                if (ally.HasInventory) ApplySkills(ally, profile);      // finds its place by the items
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

        private static void ApplySkills(Ally ally, Profile profile)
        {
            var added = new StringBuilder();
            Match item = ItemLine.Match(ally.File.Text);
            string prefix = Profile.Key(ally.Id, "");
            foreach (var p in profile.Skills)
            {
                int number;
                if (!p.Key.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)
                    || !int.TryParse(p.Key.Substring(prefix.Length), out number)) continue;
                string weapon = number.ToString(CultureInfo.InvariantCulture);
                string level = Math.Max(1, Math.Min(TopSkill, p.Value)).ToString(CultureInfo.InvariantCulture);
                if (ally.Skills.ContainsKey(weapon))
                    ally.File.Text = SkillLine.Replace(ally.File.Text,
                        m => m.Groups["weapon"].Value == weapon ? m.Groups["start"].Value + level : m.Value);
                else
                    added.Append(item.Groups["indent"].Value).Append("FighterSetWeaponSkillLevel(\"").Append(item.Groups["owner"].Value)
                        .Append("\", ").Append(weapon).Append(", ").Append(level).Append(");\r\n");
            }
            if (added.Length > 0) ally.File.Text = ally.File.Text.Insert(ItemLine.Match(ally.File.Text).Index, added.ToString());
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

        // File names often differ from the names in the game. These are the ones of its English version.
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
                case "baseball": return "Bat";
                case "blaster": return "Energy blaster";
                case "dartgun": return "Tranquilizer";
                case "nitrogen_thrower": return "Liquid nitrogen thrower";
                case "gas_grenade": return "Attack gas grenade";
                case "gasoline": return "Bottle of gasoline";
                case "vodka": return "Bottle of vodka";
                case "molotov": return "Molotov cocktail";
                case "painkiller": return "Painkillers";
                case "tranqualizing_antidotes": return "Tranquilizing antidotes";
                case "bomb_stun": return "Stun bomb";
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
