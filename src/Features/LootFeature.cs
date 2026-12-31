using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;

namespace Gorky17Trainer
{
    // One stack in a chest: one or more items of the same kind.
    internal sealed class LootSlot
    {
        public readonly List<string> Ids = new List<string>();
        public string Class;    // original kind, e.g. cw_chaingun.s
        public int Count;       // original rounds per item; 0 = the standard clip, or not ammunition
    }

    internal sealed class Chest
    {
        public string Level, FileName, Where;
        public int Phase;           // when it is reached, see Phases
        public int Rating;          // worth of the original contents, 1 to 10
        public bool CanMiss;        // behind an optional puzzle, or only open during a battle
        public List<LootSlot> Slots;
        public int Stacks;          // as listed in the chest, quest items included
        // Not chests, but guns lying around:
        public bool Scene;          // with ammunition, picked up by Ovitz in the plank scene
        public bool Boards;         // behind the boards in the factory, which take a crowbar or axe
        public bool Trunk;          // in the trunk of the car in the garage
        public bool Loose { get { return Scene || Boards || Trunk; } }

        // Each is a file of its own that includes the kind of item it is.
        public const string SceneGun = "01p_shotgun", SceneAmmo = "01p_shotgun_ammo", BoardsGun = "04cf_ion_rifle", TrunkGun = "04cg_actracting_device";

        // The most any original chest has. More might not fit its window.
        public const int MostStacks = 4, MostItems = 8;
        public const int MostMerged = 13;       // items of one stack the chest window has room for
        public const int LongestList = 159;     // of the names in one stack, in the original game

        public static readonly string[] Phases =
        {
            "Start", "Port, early", "Port", "Port, late", "Sewers", "Museum, basement", "Museum", "Museum, old ship",
            "Museum, observatory", "City", "City, late", "Laboratory"
        };

        // The files do not say how good or how late a chest is. Rated by hand: the order follows the level links
        // and the position of each chest relative to the story events; within a phase it is not certain.
        // 10 is kept for chests with a missile, lightning strike or energy beam (200 damage).
        private static Chest At(int phase, int rating, string level, string file, string where, bool canMiss = false)
        {
            return new Chest { Phase = phase, Rating = rating, Level = level, FileName = file, Where = where, CanMiss = canMiss };
        }

        private static Chest[] Table()
        {
            return new[]
            {
                At(1, 2, "01_port", "box_03_itm.itm", "Quay near the barge"),
                At(1, 7, "01_port", "box_01_itm.itm", "Near the castle gate"),
                At(2, 1, "01_port", "box_02_itm.itm", "South-west yard"),
                At(2, 3, "01_port", "box_08_itm.itm", "South yard"),
                At(2, 5, "01_port_store", "box01_store_itm.itm", "Store"),
                At(2, 4, "01_port_citadel", "box01_citadel_itm.itm", "Citadel"),
                At(2, 8, "01_port_chief", "sejf_are.are", "Safe in the harbour master's office", true),
                At(2, 10, "01_port_tunnel", "box01_tunnel_itm.itm", "Blocked tunnel", true),
                At(2, 7, "01_port", SceneGun + ".wpn", "Ovitz's find across the plank"),
                At(3, 3, "01__port_courtyard", "01cy_box1.obs_i", "Courtyard battle", true),
                At(3, 4, "01_port_castle", "box01_castle_itm.itm", "Castle"),
                At(3, 3, "01_port_silos", "box01_psilos_itm.itm", "Silos"),
                At(3, 4, "01__port_park", "01pr_box1.obs_i", "Car park battle, first crate", true),
                At(3, 3, "01__port_park", "01pr_box2.obs_i", "Car park battle, second crate", true),
                At(4, 2, "02_serwers", "box01_server_itm.itm", "Near the entrance"),
                At(4, 2, "02_serwers", "box02_server_itm.itm", "Near the exit"),
                At(5, 3, "03_museum_forgotten", "box01_musfg_itm.itm", "East side"),
                At(5, 1, "03_museum_forgotten", "box02_musfg_itm.itm", "West side"),
                At(5, 4, "03_museum_forgotten", "box03_musfg_itm.itm", "South side"),
                At(6, 5, "03_museum", "box01_museum_itm.itm", "South-east hall"),
                At(6, 4, "03_museum", "box02_museum_itm.itm", "West hall"),
                At(6, 2, "03_museum", "box03_museum_itm.itm", "South-west hall"),
                At(7, 4, "03_museum_oldship", "box01_oldship_itm.itm", "Lower deck"),
                At(7, 3, "03_museum_oldship", "box02_oldship_itm.itm", "Upper deck"),
                At(8, 4, "03_museum_observator", "box01_observatory_itm.itm", "South-west"),
                At(8, 3, "03_museum_observator", "box02_observatory_itm.itm", "By Slavsky's hut"),
                At(8, 2, "03_museum_observator", "box03_observatory_itm.itm", "East end"),
                At(8, 4, "03_museum_observator", "box04_observatory_itm.itm", "West, by the bridge"),
                At(9, 4, "04_city", "box01_city_itm.itm", "Near the museum exit"),
                At(9, 5, "04_city", "box02_city_itm.itm", "Top of the ladder"),
                At(9, 8, "04_city", "box03_city_itm.itm", "Behind the video shop"),
                At(9, 4, "04_city", "box06_city_itm.itm", "By the factory"),
                At(9, 9, "04_city_factory", BoardsGun + ".wpn", "Behind the boards in the factory", true),
                At(9, 10, "04_city", "box08_city_itm.itm", "By the lift"),
                At(9, 4, "04_city", "box09_city_itm.itm", "Main street"),
                At(9, 10, "04_city_shop", "box01_shop_itm.itm", "Shop"),
                At(9, 7, "04_city_tenement", "box01_ct_itm.itm", "Tenement"),
                At(10, 3, "04_city_elevator", "box01_elevator_itm.itm", "Lift"),
                At(10, 7, "04_city_garage", "box01_garage_itm.itm", "Garage"),
                At(10, 5, "04_city_garage", TrunkGun + ".wpn", "Car trunk in the garage", true),
                At(11, 6, "05_laboratory", "box01_lab_itm.itm", "West"),
                At(11, 2, "05_laboratory", "box02_lab_itm.itm", "North"),
                At(11, 4, "05_laboratory", "box03_lab_itm.itm", "South-west"),
                At(11, 9, "05_laboratory", "box04_lab_itm.itm", "South-east"),
                At(11, 4, "05_laboratory", "box05_lab_itm.itm", "North-east")
            };
        }

        // All chests in story order, with their original contents.
        public static List<Chest> All(GameData data)
        {
            var result = new List<Chest>();
            foreach (Chest chest in Table())
            {
                string archive = Path.Combine("dat", chest.Level, "other.dat");
                ScriptFile file = data.Files.Find(f => f.Archive.Equals(archive, StringComparison.OrdinalIgnoreCase)
                    && f.Name.Equals(chest.FileName, StringComparison.OrdinalIgnoreCase));
                if (file == null) continue;
                if (chest.FileName.StartsWith(SceneGun, StringComparison.OrdinalIgnoreCase))
                {
                    chest.Scene = true;
                    chest.Stacks = MostStacks;      // takes nothing more
                    chest.Slots = new List<LootSlot> { ReadLoose(data, SceneGun), ReadLoose(data, SceneAmmo) };
                    result.Add(chest);
                    continue;
                }
                chest.Boards = chest.FileName.StartsWith(BoardsGun, StringComparison.OrdinalIgnoreCase);
                chest.Trunk = chest.FileName.StartsWith(TrunkGun, StringComparison.OrdinalIgnoreCase);
                if (chest.Loose)
                {
                    chest.Stacks = MostStacks;
                    chest.Slots = new List<LootSlot> { ReadLoose(data, chest.Boards ? BoardsGun : TrunkGun) };
                    result.Add(chest);
                    continue;
                }
                chest.Slots = ReadSlots(Loot.WithoutComments(file.Original));
                chest.Stacks = Listed.Matches(Loot.WithoutComments(file.Original)).Count;
                result.Add(chest);
            }
            return result;
        }

        private static readonly Regex Rounds = new Regex(@"\bcounter\s*=\s*(\d+)\s*;");

        private static ScriptFile LooseFile(GameData data, string id)
        {
            string archive = Path.Combine("dat", id == BoardsGun ? "04_city_factory" : id == TrunkGun ? "04_city_garage" : "01_port", "other.dat");
            ScriptFile file = data.Files.Find(f => f.Archive.Equals(archive, StringComparison.OrdinalIgnoreCase)
                && (f.Name.Equals(id + ".wpn", StringComparison.OrdinalIgnoreCase) || f.Name.Equals(id + ".itm", StringComparison.OrdinalIgnoreCase)));
            if (file == null || Loot.ItemInclude.Matches(file.Original).Count != 1) throw new InvalidDataException("Unexpected script: " + id);
            return file;
        }

        private static LootSlot ReadLoose(GameData data, string id)
        {
            string text = Loot.WithoutComments(LooseFile(data, id).Original);
            Match rounds = Rounds.Match(text);
            var slot = new LootSlot
            {
                Class = Loot.ItemInclude.Match(text).Groups[1].Value,
                Count = rounds.Success ? int.Parse(rounds.Groups[1].Value, CultureInfo.InvariantCulture) : 0
            };
            slot.Ids.Add(id);
            return slot;
        }

        // Turns an object lying on the ground into another kind. Its id, place and the scene stay; the name shown on
        // the ground comes from the kind.
        public static void ReplaceLoose(GameData data, string id, LootChoice wanted)
        {
            const string setup = "class_init();";
            bool gun = id != SceneAmmo;
            if (!gun && wanted.Class == Loot.Nothing) wanted = new LootChoice("ca_shotgun_ammo.s", -1);     // no rounds, like the stacks everyone starts with
            if (!wanted.Class.StartsWith(gun ? "cw_" : "ca_", StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("Unexpected item lying around: " + wanted.Class);
            ScriptFile file = LooseFile(data, id);
            string text = file.Text;
            int at = text.IndexOf(setup, StringComparison.Ordinal);
            if (at < 0 || (!gun && !Rounds.IsMatch(text))) throw new InvalidDataException("Unexpected script: " + id);
            // The game first loads the original gun's values (variables\<id>.var) and then runs this script.
            // A gun sets only what it needs, so the rest is cleared before, or a shocker would want shells.
            if (gun)
            {
                string clear = "ammoUsed=0;\r\n  two_handed=0;\r\n  effect_time=0;\r\n  ";
                if (id == TrunkGun)
                {
                    clear += "accuracy_effect=0;\r\n  ";
                    text = FitTrunk(text, wanted.Class);
                }
                if (id != SceneGun) clear += "effect_power=0;\r\n  dist_effect=0;\r\n  near_effect=0;\r\n  ";
                // The missile, lightning strike and energy beam have no model of their own.
                if (!HasModel.IsMatch(Loot.WithoutComments(data.Class(wanted.Class).Original))) clear += "meshFile=\"grenade\";\r\n  ";
                text = text.Insert(at, clear);
            }
            else
            {
                int rounds;
                if (wanted.Count != 0) rounds = Math.Max(0, wanted.Count);
                else LootRandomizer.Clips.TryGetValue(wanted.Class, out rounds);
                text = Rounds.Replace(text, "counter=" + rounds.ToString(CultureInfo.InvariantCulture) + ";");
            }
            Group kind = Loot.ItemInclude.Match(text).Groups[1];
            file.Text = text.Remove(kind.Index, kind.Length).Insert(kind.Index, wanted.Class);
        }

        // Everything in the trunk is drawn three times as big. Longer models than the device's get less, so each looks as
        // long as that one. Taking it brings back the normal size, before it shows up in someone's hands.
        private static string FitTrunk(string text, string cls)
        {
            const string size = "scale = 3;", take = "Actor_QueueGOScriptFunc(hero,\"" + TrunkGun + "\",\"UniversalTake\");";
            if (text.IndexOf(size, StringComparison.Ordinal) < 0 || text.IndexOf(take, StringComparison.Ordinal) < 0)
                throw new InvalidDataException("Unexpected script: " + TrunkGun);
            double fit;
            if (!TrunkSize.TryGetValue(cls, out fit)) fit = 1.5;
            text = text.Replace(size, "scale = " + fit.ToString("0.0", CultureInfo.InvariantCulture) + ";");
            text = text.Replace(take, "Actor_QueueGOScriptFunc(hero,\"" + TrunkGun + "\",\"NormalSize\");\r\n  " + take);
            return text.TrimEnd() + "\r\n\r\nfunction NormalSize(string hero)\r\n{\r\n  scale = 1.0;\r\n};\r\n";
        }

        private static readonly Dictionary<string, double> TrunkSize = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase)
        {
            { "cw_blaster.s", 3 }, { "cw_rocket_launcher.s", 3 }, { "cw_ion_rifle.s", 2.3 }, { "cw_flame_thrower.s", 2.5 }, { "cw_nitrogen_thrower.s", 1.6 },
            { "cw_missile.s", 3 }, { "cw_lighting_strike.s", 3 }, { "cw_energy_beam.s", 3 }
        };

        private static readonly Regex HasModel = new Regex("\\bmeshFile\\s*=");

        public static readonly Regex Listed = new Regex("\\bitm_\\d+\\s*=\\s*\"[^\"]*\"\\s*;");

        private static List<LootSlot> ReadSlots(string text)
        {
            var items = new Dictionary<string, Match>(StringComparer.OrdinalIgnoreCase);
            foreach (Match m in Loot.NewCall.Matches(text)) items[m.Groups["id"].Value] = m;

            var slots = new List<LootSlot>();
            foreach (Match list in Regex.Matches(text, "\\bitm_\\d+\\s*=\\s*\"([^\"]*)\""))
            {
                LootSlot slot = null;
                foreach (string part in list.Groups[1].Value.Split(','))
                {
                    string id = part.Trim();
                    Match m;
                    if (!items.TryGetValue(id, out m) || (slot != null && slot.Ids.Contains(id))) continue;
                    string cls = m.Groups["cls"].Value;
                    if (slot == null || !slot.Class.Equals(cls, StringComparison.OrdinalIgnoreCase))
                    {
                        slot = new LootSlot { Class = cls, Count = Loot.Count(m) ?? 0 };
                        slots.Add(slot);
                    }
                    slot.Ids.Add(id);
                }
            }
            return slots;
        }
    }

    internal static class Loot
    {
        public const string Nothing = "none";      // as the kind of an item: it is taken out

        // Item_New("id","class.s"[,"owner"][,count])
        public static readonly Regex NewCall = new Regex(
            "\\b(?:Item|Weapon)_New\\s*\\(\\s*\"(?<id>[^\"]+)\"\\s*,\\s*\"(?<cls>[^\"]+)\"\\s*(?:,\\s*\"[^\"]*\"\\s*)?(?:,\\s*(?<count>\\d+)\\s*)?\\)");

        private static readonly Regex Comments = new Regex(@"//[^\n]*|/\*.*?\*/", RegexOptions.Singleline);
        public static readonly Regex ItemInclude = new Regex(@"#include\s+(?:classes\\)?(c[wai]_\w+\.s)\b", RegexOptions.IgnoreCase);

        public static string WithoutComments(string text) { return Comments.Replace(text, ""); }

        // Comments blanked out, so positions stay the same.
        public static string Blank(string text) { return Comments.Replace(text, m => new string(' ', m.Length)); }

        public static int? Count(Match call)
        {
            Group g = call.Groups["count"];
            return g.Success ? int.Parse(g.Value, CultureInfo.InvariantCulture) : (int?)null;
        }

        // Kinds of items a player can really get: in a chest, lying around, handed out or carried by an ally.
        // The game has leftovers that never appear, such as the revolver and the flare gun.
        public static HashSet<string> Obtainable(GameData data)
        {
            var result = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (ScriptFile f in data.Files)
            {
                if (f.Name.StartsWith(@"classes\", StringComparison.OrdinalIgnoreCase)) continue;
                if (!f.Is(".itm") && !f.Is(".obs_i") && !f.Is(".are") && !f.Is(".hro") && !f.Is(".wpn")) continue;
                string text = WithoutComments(f.Original);
                foreach (Match m in NewCall.Matches(text))
                    if (Count(m) != 0) result.Add(m.Groups["cls"].Value);
                if (f.Is(".itm") || f.Is(".wpn"))
                    foreach (Match m in ItemInclude.Matches(text)) result.Add(m.Groups[1].Value);
            }
            return result;
        }

        // "Uzi ammo x12", "3 x Grenade"
        public static string Describe(string cls, int amount)
        {
            string name = AllyFeature.ItemName(cls.Substring(3, cls.Length - 5));
            if (LootRandomizer.Clips.ContainsKey(cls)) return name + " x" + amount;
            return amount > 1 ? amount + " x " + name : name;
        }

        // Rounds of ammunition, otherwise items
        public static int Amount(LootSlot slot, string cls, int count, int more = 0)
        {
            int clip;
            return LootRandomizer.Clips.TryGetValue(cls, out clip) ? (count == 0 ? clip : count) * slot.Ids.Count : slot.Ids.Count + more;
        }
    }

    // Puts the chosen items in the chests. Items keep their ids; only what they are changes.
    internal sealed class LootFeature : IFeature
    {
        // The original rocket launcher. The hotel door in the city opens to the item with this id.
        public const string DoorKey = "04c_rocket_launcher";
        public const string Launcher = "cw_rocket_launcher.s";
        private const string DoorArchive = @"dat\04_city\other.dat", DoorFile = "04c_exit2entrance.are";

        public void Apply(GameData data, Profile profile)
        {
            if (profile.Loot.Count == 0 && profile.ExtraLoot.Count == 0 && profile.MoreLoot.Count == 0) return;
            int number = 0;
            string otherLauncher = null;
            foreach (Chest chest in Chest.All(data))
            {
                // These numbers name items kept in saves, so a chest must keep its number when the table grows.
                if (!chest.Loose) number++;
                string archive = Path.Combine("dat", chest.Level, "other.dat");
                ScriptFile file = data.Files.Find(f => f.Archive.Equals(archive, StringComparison.OrdinalIgnoreCase)
                    && f.Name.Equals(chest.FileName, StringComparison.OrdinalIgnoreCase));
                var gone = new List<string>();
                foreach (LootSlot slot in chest.Slots)
                    foreach (string id in slot.Ids)
                    {
                        LootChoice wanted;
                        if (!profile.Loot.TryGetValue(id, out wanted)) continue;
                        if (wanted.Class == Loot.Nothing && !chest.Loose)
                        {
                            gone.Add(id);
                            continue;
                        }
                        if (data.Class(wanted.Class) == null && wanted.Class != Loot.Nothing) throw new InvalidDataException("Unknown item: " + wanted.Class);
                        if (chest.Loose) Chest.ReplaceLoose(data, id, wanted);
                        else file.Text = Replace(file.Text, id, wanted);
                        if (otherLauncher == null && wanted.Class.Equals(Launcher, StringComparison.OrdinalIgnoreCase)
                            && !id.Equals(DoorKey, StringComparison.OrdinalIgnoreCase)) otherLauncher = id;
                    }
                string name = chest.Level + " " + chest.FileName, code = number.ToString("00", CultureInfo.InvariantCulture);
                char stack = 'a';
                foreach (LootSlot slot in chest.Slots)
                {
                    int more;
                    char letter = stack++;
                    if (chest.Loose || !profile.MoreLoot.TryGetValue(slot.Ids[0], out more)) continue;
                    LootChoice now;
                    string cls = profile.Loot.TryGetValue(slot.Ids[0], out now) ? now.Class : slot.Class;
                    if (LootRandomizer.Clips.ContainsKey(cls) || cls == Loot.Nothing || more < 1 || slot.Ids.Count + more > Chest.MostItems)
                    throw new InvalidDataException("Unexpected number of items: " + slot.Ids[0]);
                    file.Text = WithMore(file.Text, name, slot.Ids[0], "xh" + code + letter, cls, more);
                }
                if (gone.Count > 0) file.Text = Without(file.Text, name, gone);
                LootChoice extra;
                if (!profile.ExtraLoot.TryGetValue(Profile.Key(chest.Level, chest.FileName), out extra))
                {
                    if (!chest.Loose) file.Text = Merged(file.Text, name);
                    continue;
                }
                if (data.Class(extra.Class) == null || !extra.Class.StartsWith("cw_", StringComparison.OrdinalIgnoreCase)
                    || extra.Count < 1 || extra.Count > Chest.MostItems) throw new InvalidDataException("Unexpected extra item: " + extra.Class);
                file.Text = Merged(WithStack(file.Text, name, "xt" + code, extra), name);
            }
            if (otherLauncher != null) OpenDoorWith(data, otherLauncher);
        }

        private static readonly Regex StackList = new Regex("\\bitm_(\\d+)\\s*=\\s*\"(?<ids>[^\"]*)\"\\s*;");

        // Adds items to a stack, right after its first one. Closes the gap in the list of the old ship's ultrahealers.
        private static string WithMore(string text, string chest, string first, string prefix, string cls, int more)
        {
            string plain = Loot.Blank(text);
            Group list = null;
            var all = new List<string>();
            foreach (Match m in StackList.Matches(plain))
            {
                List<string> ids = new List<string>(m.Groups["ids"].Value.Split(',')).FindAll(i => i.Trim().Length > 0);
                if (!ids.Exists(i => i.Trim().Equals(first, StringComparison.OrdinalIgnoreCase))) continue;
                list = m.Groups["ids"];
                all = ids;
            }
            Match made = null;
            foreach (Match m in Loot.NewCall.Matches(plain))
                if (m.Groups["id"].Value.Equals(first, StringComparison.OrdinalIgnoreCase)) made = m;
            if (list == null || made == null || made.Index < list.Index) throw new InvalidDataException("Unexpected chest script: " + chest);
            int place = all.FindIndex(i => i.Trim().Equals(first, StringComparison.OrdinalIgnoreCase));
            string create = "";
            for (int i = 1; i <= more; i++)
            {
                all.Insert(place + i, prefix + i);
                create += (cls.StartsWith("cw_", StringComparison.OrdinalIgnoreCase) ? "Weapon" : "Item") + "_New(\"" + prefix + i + "\",\"" + cls + "\");\r\n  ";
            }
            // The later place first, so the earlier one stays valid.
            return text.Insert(made.Index, create).Remove(list.Index, list.Length).Insert(list.Index, string.Join(",", all.ToArray()));
        }

        // Puts two stacks of the same kind together, as the original game never has any. The game shows one number for a
        // stack: all rounds of ammunition, otherwise the items.
        private static string Merged(string text, string chest)
        {
            var kinds = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (Match m in Loot.NewCall.Matches(Loot.Blank(text))) kinds[m.Groups["id"].Value] = m.Groups["cls"].Value;
            var stacks = new List<string>();
            var stackKinds = new List<string>();
            bool merged = false;
            foreach (Match m in StackList.Matches(Loot.Blank(text)))
            {
                string ids = m.Groups["ids"].Value, kind = null;
                foreach (string id in ids.Split(','))       // items the story hands out are created elsewhere
                    if (kind == null && !kinds.TryGetValue(id.Trim(), out kind)) break;
                int same = kind == null ? -1 : stackKinds.FindIndex(k => kind.Equals(k, StringComparison.OrdinalIgnoreCase));
                if (same >= 0)
                {
                    string both = stacks[same].TrimEnd(',', ' ') + "," + ids;
                    if (both.Length <= Chest.LongestList && both.Split(',').Length <= Chest.MostMerged)
                    {
                        stacks[same] = both;
                        merged = true;
                        continue;
                    }
                }
                stacks.Add(ids);
                stackKinds.Add(kind);
            }
            return merged ? WithStacks(text, chest, stacks, new List<string>()) : text;
        }

        // Takes items out: no longer created or listed. Stacks after an emptied one move up.
        private static string Without(string text, string chest, List<string> gone)
        {
            var left = new List<string>();
            foreach (Match m in StackList.Matches(Loot.Blank(text)))
            {
                string ids = string.Join(",", Array.FindAll(m.Groups["ids"].Value.Split(','),
                    id => !gone.Exists(g => g.Equals(id.Trim(), StringComparison.OrdinalIgnoreCase))));
                if (ids.Length > 0) left.Add(ids);
            }
            return WithStacks(text, chest, left, gone);
        }

        // Lists these stacks, as many as before or fewer, and no longer creates the items that are gone.
        private static string WithStacks(string text, string chest, List<string> left, List<string> gone)
        {
            Predicate<string> isGone = id => gone.Exists(g => g.Equals(id.Trim(), StringComparison.OrdinalIgnoreCase));
            string plain = Loot.Blank(text);
            MatchCollection lists = StackList.Matches(plain);
            Match count = Regex.Match(plain, @"\bcnt_itm\s*=\s*(\d+)\s*;");
            if (lists.Count == 0 || !count.Success || count.Groups[1].Value != lists.Count.ToString(CultureInfo.InvariantCulture))
                throw new InvalidDataException("Unexpected chest script: " + chest);
            for (int i = 0; i < lists.Count; i++)
                if (lists[i].Groups[1].Value != (i + 1).ToString(CultureInfo.InvariantCulture))
                    throw new InvalidDataException("Unexpected chest script: " + chest);
            if (left.Count == 0) throw new InvalidDataException("Nothing left in the chest: " + chest);

            // start -> length and new text; applied from the end, so earlier positions stay valid
            var changes = new SortedDictionary<int, KeyValuePair<int, string>>();
            for (int i = 0; i < lists.Count; i++)
            {
                Group ids = lists[i].Groups["ids"];
                if (i < left.Count) changes[ids.Index] = new KeyValuePair<int, string>(ids.Length, left[i]);
                else changes[lists[i].Index] = new KeyValuePair<int, string>(lists[i].Length, "");
            }
            changes[count.Groups[1].Index] = new KeyValuePair<int, string>(count.Groups[1].Length, left.Count.ToString(CultureInfo.InvariantCulture));
            foreach (Match m in Loot.NewCall.Matches(plain))
            {
                if (!isGone(m.Groups["id"].Value)) continue;
                int end = plain.IndexOf(';', m.Index + m.Length);
                if (end < 0) throw new InvalidDataException("Unexpected chest script: " + chest);
                changes[m.Index] = new KeyValuePair<int, string>(end + 1 - m.Index, "");
            }
            var places = new List<int>(changes.Keys);
            for (int i = places.Count - 1; i >= 0; i--) text = text.Remove(places[i], changes[places[i]].Key).Insert(places[i], changes[places[i]].Value);
            return text;
        }

        // Adds a stack of weapons: declared, listed, counted and created like the chest's own ones.
        private static string WithStack(string text, string chest, string prefix, LootChoice extra)
        {
            string plain = Loot.Blank(text);
            MatchCollection declared = Regex.Matches(plain, @"\bstring\s+itm_(\d+)\s*;"), listed = Chest.Listed.Matches(plain);
            MatchCollection made = Regex.Matches(plain, @"\b(?:Item|Weapon)_New\s*\([^)]*\)\s*;");
            Match count = Regex.Match(plain, @"\bcnt_itm\s*=\s*(\d+)\s*;");
            int have = listed.Count;
            if (have == 0 || have >= Chest.MostStacks || declared.Count == 0 || made.Count == 0
                || !count.Success || count.Groups[1].Value != have.ToString(CultureInfo.InvariantCulture))
                throw new InvalidDataException("Unexpected chest script: " + chest);
            string name = "itm_" + (have + 1);
            var ids = new List<string>();
            string create = "";
            for (int i = 1; i <= extra.Count; i++)
            {
                ids.Add(prefix + "_" + i);
                create += "\r\n  Weapon_New(\"" + prefix + "_" + i + "\",\"" + extra.Class + "\");";
            }

            var inserts = new SortedDictionary<int, string>();
            bool spare = false;     // some chests declare more names than they use
            foreach (Match m in declared) spare |= m.Groups[1].Value == (have + 1).ToString(CultureInfo.InvariantCulture);
            if (!spare) inserts[End(declared)] = "\r\nstring " + name + ";";
            inserts[End(listed)] = "\r\n  " + name + " = \"" + string.Join(",", ids.ToArray()) + "\";";
            inserts[End(made)] = create;
            inserts[count.Groups[1].Index] = null;
            var places = new List<int>(inserts.Keys);
            for (int i = places.Count - 1; i >= 0; i--)     // from the end, so earlier positions stay valid
            {
                if (inserts[places[i]] != null) text = text.Insert(places[i], inserts[places[i]]);
                else text = text.Remove(places[i], count.Groups[1].Length).Insert(places[i], (have + 1).ToString(CultureInfo.InvariantCulture));
            }
            return text;
        }

        private static int End(MatchCollection found)
        {
            Match last = found[found.Count - 1];
            return last.Index + last.Length;
        }

        // Makes the hotel door accept one more item, the way the museum monitors accept two key cards.
        // What lies in the original launcher's place still works too, so nobody gets stuck without the other one.
        // The door also needs the special rocket from the city chest, but no ammunition.
        private static void OpenDoorWith(GameData data, string id)
        {
            ScriptFile door = data.Files.Find(f => f.Archive.Equals(DoorArchive, StringComparison.OrdinalIgnoreCase)
                && f.Name.Equals(DoorFile, StringComparison.OrdinalIgnoreCase));
            const string declare = "string use_item_1;", assign = "use_item_1 = \"" + DoorKey + "\";";
            const string check = "if (s_stricmp(item,\"" + DoorKey + "\")==0)";
            string text = door == null ? "" : door.Text;
            int start = text.IndexOf(check, StringComparison.Ordinal), end = text.LastIndexOf("};", StringComparison.Ordinal);
            if (start < 0 || end < start || !text.Contains(declare) || !text.Contains(assign))
                throw new InvalidDataException("Unexpected script of the hotel door.");
            text = text.Insert(start, text.Substring(start, end - start).Replace(DoorKey, id) + "\r\n  ");
            text = text.Replace(assign, assign + "\r\n  use_item_2 = \"" + id + "\";");
            door.Text = text.Replace(declare, declare + "\r\nstring use_item_2;");
        }

        private static string Replace(string text, string id, LootChoice wanted)
        {
            return Loot.NewCall.Replace(text, m =>
            {
                if (!m.Groups["id"].Value.Equals(id, StringComparison.OrdinalIgnoreCase)) return m.Value;
                bool weapon = wanted.Class.StartsWith("cw_", StringComparison.OrdinalIgnoreCase);
                return (weapon ? "Weapon_New(\"" : "Item_New(\"") + m.Groups["id"].Value + "\",\"" + wanted.Class + "\""
                    + (wanted.Count > 0 ? "," + wanted.Count.ToString(CultureInfo.InvariantCulture) : "") + ")";
            });
        }
    }
}
