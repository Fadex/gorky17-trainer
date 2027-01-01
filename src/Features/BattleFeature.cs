using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace Gorky17Trainer
{
    // A kind of monster that may turn up in any battle, or a soldier who may join other soldiers.
    internal sealed class Monster
    {
        public string Name;             // e.g. garcia, from ft_garcia.ss
        public int Size;                // squares per side: 1 or 2
        public int Health, Damage;
        public bool Soldier;
        public string Fighter;          // text of a typical fighter file
        public readonly List<string> Attacks = new List<string>();     // texts of its weapon files

        // Those that hit from afar, by the attack patterns built into gorky17.exe: Garcia, Fang and Jetelmer reach
        // 5 or 6 squares, Lucy 5, the Sister of Mercy 4, and the Squeaker sprays 12 squares in front of it.
        // All others have to stand next to their victim. (The scripts' "longAttack" does not tell this reliably.)
        private static readonly string[] Shooters = { "garcia", "fang", "jetelmer", "lucy", "sisterofmercy", "squeaker" };
        public bool Ranged { get { return Array.IndexOf(Shooters, Name) >= 0; } }

        // Worth fearing when it joins a battle, unlike one that only soaks up bullets.
        public bool Menacing { get { return Ranged || (Bite >= 15 && Bite * 4 >= Health); } }

        public const string Freezer = "reverendinsect";

        // What an attack is worth in damage, on top of the plain number
        private double Bite
        {
            get
            {
                switch (Name)
                {
                    case "headnail": case "jetelmer": return 2 * Damage;    // strike twice
                    case "invisible": return 2 * Damage;                    // poisons, and is hard to keep track of
                    case "garcia": return 0.75 * Damage;                    // half of the time it hits from close by, for half
                    case "needle": return Damage + 15;                      // stuns
                    case Freezer: return Damage + 10;                       // freezes
                    default: return Damage;
                }
            }
        }

        // Rough strength: toughness times bite, and more for those that need not come close. Health far beyond the bite
        // does not count, as it takes time but does no harm.
        public double Power { get { return Math.Sqrt(Math.Min(Health, 5 * Bite) * (Bite + 10.0)) * (Ranged ? 1.2 : 1); } }
        public string Title { get { return EnemyFeature.EnemyName("ft_" + Name + ".ss"); } }
    }

    // Somebody or something standing in a battle.
    internal sealed class Fighter
    {
        public string Id;
        public string Class;            // e.g. garcia
        public ScriptFile File;
        public int X, Y;                // first (or destination) square
        public bool Later;              // comes as a reinforcement
        public int Turn;                // earliest turn it comes; 0 if it depends on something else
        public int TurnAt, TurnLength;  // where that number is in the level script
        public Monster Monster;         // null if it always stays as it is
        public int Health;
        public bool Rooted;             // never moves
    }

    internal sealed class Arrival
    {
        public int FromX, FromY, X, Y;
        public int Place;               // those with the same number use the same door or side
        public bool Flown;              // over a wall, a fence or water
    }

    // One battle: who takes part, where they stand and how the battlefield looks.
    internal sealed class Battle
    {
        public string Level, Where, Story;      // Story: why nobody is replaced here; null = monsters may change
        public bool NoArrivals;
        public bool Boss;                       // a boss takes part
        public string Soldiers;                 // the kind of soldier fought here, e.g. c_nato; null = none
        public bool Special { get { return Boss || Soldiers != null; } }
        public double Progress;                 // how far into the game: 0 = first battle, 1 = last
        public bool Haunted { get { return Level == "05__lab_generatorentrance"; } }     // the fight against the invisible ones, in a closed room
        public bool Timed { get { return Level == "03__museum_redcard"; } }      // a bomb kills everyone after the enemies' sixth turn
        public bool Flock { get { return Level == "03__museum_chopper"; } }      // nine Pain Gods on a rooftop
        public bool Incubi { get { return Level == "05__lab_incubus"; } }        // their charges go off later, so they need somebody who stuns or freezes
        public bool Roof { get { return Level == "04__city_hotelroof"; } }       // closed all around: only those that fly or appear out of nowhere get in
        public bool Own { get { return Haunted || Flock || Incubi; } }           // gets a kind of reinforcements of its own
        public string[] Keep = { };             // fighters that cutscenes or special rules need

        public string Archive;
        public ScriptFile Script;
        public readonly List<Fighter> Enemies = new List<Fighter>();
        public readonly List<int[]> Landings = new List<int[]>();          // squares original reinforcements head for
        public readonly List<int[]> Heroes = new List<int[]>();
        public readonly List<int[]> Objects = new List<int[]>();            // crates, barrels, scenery
        public string[] Map;                    // rows of '.' (free) and 'O'

        public int Chapter { get { return int.Parse(Level.Substring(0, 2), CultureInfo.InvariantCulture); } }
        public int Width { get { return Map[0].Length; } }
        public int Height { get { return Map.Length; } }

        private static Battle At(string level, string where, string story = null, bool noArrivals = false, params string[] keep)
        {
            return new Battle { Level = level, Where = where, Story = story, NoArrivals = noArrivals, Keep = keep };
        }

        private static readonly string[] BossNames =
        {
            "judge", "grandma", "smokerider", "guard", "fatman", "medusa", "stinger", "cripple", "puppet", "messiah", "incubus", "schizo"
        };

        // In story order as far as the level links tell. Bosses stay because they are not in the list of
        // monsters at all; the reasons here are for whole battles.
        private static Battle[] Table()
        {
            const string Boss = "boss", Shown = "shown in a cutscene", Soldiers = "story, soldiers";
            return new[]
            {
                At("01__port_bulldozer", "Port, bulldozer", Shown),
                At("01__port_heavy", "Port, two sphinxes", Shown),
                At("01__port_barge", "Port, barge"),
                At("01__port_castlegate", "Port, castle gate", null, false, "garcia"),
                At("01__port_store", "Port, store", Boss),
                At("01__port_truck", "Port, truck"),
                At("01__port_citadel", "Port, citadel", Boss),
                At("01__port_trabant", "Port, meeting Dobrovsky"),
                At("01__port_bulldozer2", "Port, broken floor"),
                At("01__port_courtyard", "Port, courtyard", Boss),
                At("01__port_silos", "Port, silos", null, false, "01sl_hound", "01sl_hound2", "01sl_hound3"),
                At("01__port_park", "Port, car park"),
                At("02__sewers_shogoth", "Sewers"),
                At("03__museum_monuments", "Museum basement, monuments"),
                At("03__museum_lumber", "Museum basement, lumber room"),
                At("03__museum_corner", "Museum, corner"),
                At("03__museum_stairs", "Museum, stairs"),
                At("03__museum_monitor", "Museum, monitors"),
                At("03__museum_guard", "Museum, the Guard"),
                At("03__museum_fatman", "Museum, the Fatman"),
                At("03__museum_redcard", "Museum, red card", noArrivals: true),
                At("03__museum_orangecard", "Museum, orange card"),
                At("03__museum_osdn", "Museum, old ship"),
                At("03__museum_child", "Museum, the child"),
                At("03__museum_medusa'sdeath", "Museum, Medusa"),
                At("03__museum_chopper", "Observatory, helicopter"),
                At("03__museum_stinger", "Observatory, the Stinger", Boss),
                At("04__city_factoryentrance", "City, factory"),
                At("04__city_highway", "City, highway"),
                At("04__city_backofvideoshop", "City, behind the video shop", Boss),
                At("04__city_streentotenenment", "City, street to the tenement"),
                At("04__city_passing", "City, passage", Boss),
                At("04__city_trapatthetruck", "City, trap at the truck"),
                At("04__city_mfd", "City, parking area", "story"),
                At("04__city_crossing", "City, crossing", Soldiers),
                At("04__city_hotelentrance", "City, hotel entrance"),
                At("04__city_hotelroof", "City, hotel roof"),
                At("04__elevator_messiah", "Lift, the Messiah", Boss),
                At("05__lab_generatorentrance", "Laboratory, generator"),
                At("05__lab_rightlowercorner", "Laboratory, corner"),
                At("05__lab_incubus", "Laboratory, the Incubi"),
                At("05__lab_group3", "Laboratory, soldiers", Soldiers),
                At("05__lab_lamare", "Laboratory, Lamare", Soldiers),
                At("05__lab_thelastbattle", "Laboratory, last battle", Boss)
            };
        }

        private static readonly Regex Placing = new Regex(
            "\\bPlaceActor\\s*\\(\\s*\"([^\"]+)\"\\s*,\\s*(-?\\d+)\\s*,\\s*(-?\\d+)", RegexOptions.IgnoreCase);
        private static readonly Regex Scenery = new Regex(
            "\\bPlaceCombatActor\\s*\\(\\s*\"[^\"]+\"\\s*,\\s*(-?[\\d.]+)\\s*,\\s*(-?[\\d.]+)");
        private static readonly Regex Appearing = new Regex(
            "\\bAIEnemyAppear\\s*\\(\\s*\"([^\"]+)\"\\s*,\\s*(-?\\d+)\\s*,\\s*(-?\\d+)\\s*,\\s*(-?\\d+)\\s*,\\s*(-?\\d+)");
        private static readonly Regex TurnTest = new Regex(@"\bturnNo\s*>=\s*(\d+)");

        public static List<Battle> All(GameData data, Dictionary<string, Monster> monsters)
        {
            var result = new List<Battle>();
            Battle[] table = Table();
            foreach (Battle b in table)
            {
                b.Progress = Array.IndexOf(table, b) / (table.Length - 1.0);
                b.Archive = Path.Combine("dat", b.Level, "other.dat");
                List<ScriptFile> files = data.Files.FindAll(f => f.Archive.Equals(b.Archive, StringComparison.OrdinalIgnoreCase));
                b.Script = files.Find(f => f.Name.Equals(b.Level + ".lev", StringComparison.OrdinalIgnoreCase));
                ScriptFile map = files.Find(f => f.Name.Equals(b.Level + ".cm", StringComparison.OrdinalIgnoreCase));
                if (b.Script == null || map == null) continue;
                b.Read(files, map.Original, monsters);
                b.Boss = b.Enemies.Exists(e => Array.IndexOf(BossNames, e.Class) >= 0);
                foreach (Fighter f in b.Enemies)
                    if (monsters.ContainsKey(f.Class) && monsters[f.Class].Soldier) b.Soldiers = f.Class;
                foreach (Fighter f in b.Enemies)
                {
                    ScriptFile cls = data.Class("ft_" + f.Class + ".ss");
                    f.Health = cls == null ? 0 : ScriptText.Get(cls.Original, "max_hp") ?? 0;
                    f.Rooted = cls != null && ScriptText.Get(cls.Original, "moveLock") == 1;
                }
                result.Add(b);
            }
            return result;
        }

        private void Read(List<ScriptFile> files, string map, Dictionary<string, Monster> monsters)
        {
            int height = int.Parse(Regex.Match(map, @"height=(\d+)").Groups[1].Value, CultureInfo.InvariantCulture);
            var rows = new List<string>();
            foreach (Match m in Regex.Matches(map, @"^[O.]+(?=\r?$)", RegexOptions.Multiline))
                if (rows.Count < height) rows.Add(m.Value);
            Map = rows.ToArray();

            string text = BattleFeature.Blank(Script.Original);
            int arrivals = text.IndexOf("function CombatEnemiesAppear", StringComparison.Ordinal);
            if (arrivals < 0) arrivals = text.Length;

            foreach (ScriptFile f in files)
            {
                if (!f.Is(".ftr")) continue;
                string id = f.FileName.Substring(0, f.FileName.Length - 4);
                string cls = BattleFeature.ClassOf(f.Original);
                var fighter = new Fighter { Id = id, Class = cls, File = f };
                bool present = false;
                foreach (Match m in Placing.Matches(text))
                    if (Same(m.Groups[1].Value, id))
                    {
                        fighter.X = Number(m, 2);
                        fighter.Y = Number(m, 3);
                        present = true;
                    }
                foreach (Match m in Appearing.Matches(text))
                {
                    if (!Same(m.Groups[1].Value, id)) continue;
                    if (!present)
                    {
                        fighter.X = Number(m, 4);
                        fighter.Y = Number(m, 5);
                        if (m.Index > arrivals)
                        {
                            fighter.Later = true;
                            FindTurn(text, arrivals, m.Index, fighter);
                        }
                    }
                    present = true;
                }
                if (!present) continue;     // left over in the game's files, never appears

                Monster monster;
                if (Story == null && !Array.Exists(Keep, k => Same(k, id)) && monsters.TryGetValue(cls, out monster) && !monster.Soldier)
                    fighter.Monster = monster;
                Enemies.Add(fighter);
            }

            foreach (Match m in Placing.Matches(text))
            {
                string id = m.Groups[1].Value;
                if (Enemies.Exists(e => Same(e.Id, id))) continue;
                (id.IndexOf('_') < 0 ? Heroes : Objects).Add(new[] { Number(m, 2), Number(m, 3) });
            }
            foreach (Match m in Scenery.Matches(text))
            {
                int x = (int)double.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture);
                int y = (int)double.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture);
                for (int dx = -1; dx <= 1; dx++)
                    for (int dy = -1; dy <= 1; dy++) Objects.Add(new[] { x + dx, y + dy });
            }
            foreach (Match m in Appearing.Matches(text))
            {
                Fighter who = Enemies.Find(e => Same(e.Id, m.Groups[1].Value));
                if (who != null && who.Later) Landings.Add(new[] { Number(m, 4), Number(m, 5) });
            }
        }

        // The turn test belonging to an arrival: the closest one before it, with no other arrival in between.
        private static void FindTurn(string text, int start, int end, Fighter fighter)
        {
            Match last = null;
            foreach (Match m in TurnTest.Matches(text, start)) if (m.Index < end) last = m;
            if (last == null) return;
            foreach (Match m in Appearing.Matches(text, last.Index)) if (m.Index < end) return;
            fighter.Turn = Number(last, 1);
            fighter.TurnAt = last.Groups[1].Index;
            fighter.TurnLength = last.Groups[1].Length;
        }

        private static int Number(Match m, int group) { return int.Parse(m.Groups[group].Value, CultureInfo.InvariantCulture); }
        private static bool Same(string a, string b) { return a.Equals(b, StringComparison.OrdinalIgnoreCase); }

        public bool Free(int x, int y, int size)
        {
            for (int dx = 0; dx < size; dx++)
                for (int dy = 0; dy < size; dy++)
                    if (x + dx < 0 || y + dy < 0 || x + dx >= Width || y + dy >= Height || Map[y + dy][x + dx] != '.') return false;
            return true;
        }

        // Squares a monster of this size can walk to starting next to the heroes.
        public bool[,] Reachable(int size)
        {
            var seen = new bool[Width, Height];
            var queue = new Queue<int[]>();
            foreach (int[] hero in Heroes)
                for (int dx = -2; dx <= 1; dx++)
                    for (int dy = -2; dy <= 1; dy++) Visit(hero[0] + dx, hero[1] + dy, size, seen, queue);
            while (queue.Count > 0)
            {
                int[] p = queue.Dequeue();
                Visit(p[0] + 1, p[1], size, seen, queue);
                Visit(p[0] - 1, p[1], size, seen, queue);
                Visit(p[0], p[1] + 1, size, seen, queue);
                Visit(p[0], p[1] - 1, size, seen, queue);
            }
            return seen;
        }

        private void Visit(int x, int y, int size, bool[,] seen, Queue<int[]> queue)
        {
            if (!Free(x, y, size) || seen[x, y]) return;
            seen[x, y] = true;
            queue.Enqueue(new[] { x, y });
        }
    }

    // Replaces monsters in battles, changes when reinforcements come and adds new ones.
    // Which ones is decided by BattleRandomizer; this only carries it out.
    internal sealed class BattleFeature : IFeature
    {
        // Every ordinary monster of the game. Not here: bosses and their helpers, soldiers, Medusa and the child,
        // and the Shoggoth, which has no attack in the game's files.
        private static readonly string[] Names =
        {
            "sphinx", "hound", "rc28", "garcia", "cutterpill", "hornet", "fang", "headnail", "jetelmer", "paingod", "siner",
            "lilith", "lucy", "reverendinsect", "needle", "squeaker", "sisterofmercy", "harvester", "invisible"
        };

        // Ordinary soldiers. Only sent to battles against their own kind.
        private static readonly string[] SoldierNames = { "c_specnaz", "c_nato" };

        private static readonly Regex OwnerLine = new Regex(@"^([ \t]*Owner[ \t]*=[ \t]*"")([^""]*)("")", RegexOptions.Multiline);
        private static readonly Regex Orders = new Regex(@"\bAI(?:TargetLock|GuardPoint)\s*\([^;]*\);");

        // The text with comments blanked out, so positions stay the same.
        public static string Blank(string text)
        {
            return Regex.Replace(text, @"//[^\r\n]*", m => new string(' ', m.Length));
        }

        public static string ClassOf(string fighter)
        {
            Match m = Regex.Match(Blank(fighter), @"#include[ \t]+(?:classes\\)?ft_(\w+)\.ss", RegexOptions.IgnoreCase);
            return m.Success ? m.Groups[1].Value.ToLowerInvariant() : "";
        }

        private static string Owner(ScriptFile weapon)
        {
            MatchCollection found = OwnerLine.Matches(Blank(weapon.Original));
            return found.Count == 0 ? "" : found[found.Count - 1].Groups[2].Value;
        }

        private static List<ScriptFile> WeaponsOf(GameData data, string archive, string id)
        {
            List<ScriptFile> result = data.Files.FindAll(f => !f.Added && f.Is(".wpn") && f.Archive.Equals(archive, StringComparison.OrdinalIgnoreCase)
                && Owner(f).Equals(id, StringComparison.OrdinalIgnoreCase));
            result.Sort((a, b) => string.CompareOrdinal(a.Name, b.Name));
            return result;
        }

        public static Dictionary<string, Monster> Monsters(GameData data)
        {
            var result = new Dictionary<string, Monster>(StringComparer.OrdinalIgnoreCase);
            foreach (ScriptFile f in data.Files)
            {
                if (!f.Is(".ftr") || f.Added || f.Archive.IndexOf("04__city_mfd", StringComparison.OrdinalIgnoreCase) >= 0) continue;
                string name = ClassOf(f.Original);
                Monster known;
                bool soldier = Array.IndexOf(SoldierNames, name) >= 0;
                if (soldier && f.Original.Contains("meshFile")) continue;       // the NATO captain, who has a far stronger gun
                if ((!soldier && Array.IndexOf(Names, name) < 0) || Orders.IsMatch(Blank(f.Original))) continue;
                List<ScriptFile> weapons = WeaponsOf(data, f.Archive, f.FileName.Substring(0, f.FileName.Length - 4));
                if (weapons.Count == 0 || (result.TryGetValue(name, out known) && known.Attacks.Count >= weapons.Count)) continue;

                ScriptFile cls = data.Class("ft_" + name + ".ss");
                if (cls == null) continue;
                var monster = new Monster
                {
                    Name = name,
                    Soldier = soldier,
                    Fighter = f.Original,
                    Size = ScriptText.Get(cls.Original, "charSize") == 4 ? 2 : 1,
                    Health = ScriptText.Get(cls.Original, "max_hp") ?? 0
                };
                foreach (ScriptFile w in weapons)
                {
                    monster.Attacks.Add(w.Original);
                    foreach (Match m in GameData.Include.Matches(w.Original))
                    {
                        ScriptFile attack = data.Class(m.Groups[1].Value);
                        if (attack != null) monster.Damage = Math.Max(monster.Damage, ScriptText.Get(attack.Original, "max_damage") ?? 0);
                    }
                }
                if (monster.Damage == 0) monster.Damage = 15;       // the reverend insect's attack has no damage of its own
                result[name] = monster;
            }
            return result;
        }

        public void Apply(GameData data, Profile profile)
        {
            if (profile.Monsters.Count == 0 && profile.Arrivals.Count == 0 && profile.Reinforcements.Count == 0) return;
            Dictionary<string, Monster> monsters = Monsters(data);
            List<Battle> battles = Battle.All(data, monsters);
            for (int number = 0; number < battles.Count; number++)
            {
                Battle b = battles[number];
                foreach (Fighter f in b.Enemies)
                {
                    string wanted;
                    if (f.Monster != null && profile.Monsters.TryGetValue(Profile.Key(b.Level, f.Id), out wanted)) Replace(data, b, f, Find(monsters, wanted));
                }

                // Later positions first, so the earlier ones stay valid.
                var moved = b.Enemies.FindAll(f => f.Turn > 0 && profile.Arrivals.ContainsKey(Profile.Key(b.Level, f.Id)));
                moved.Sort((x, y) => y.TurnAt.CompareTo(x.TurnAt));
                foreach (Fighter f in moved)
                    b.Script.Text = b.Script.Text.Remove(f.TurnAt, f.TurnLength).Insert(f.TurnAt,
                        profile.Arrivals[Profile.Key(b.Level, f.Id)].ToString(CultureInfo.InvariantCulture));

                List<Reinforcement> extra = profile.Reinforcements.FindAll(r => r.Level.Equals(b.Level, StringComparison.OrdinalIgnoreCase));
                if (extra.Count == 0) continue;
                var ids = new List<string>();
                foreach (Reinforcement r in extra)
                {
                    string id = "x" + number.ToString("00", CultureInfo.InvariantCulture) + "_" + (ids.Count + 1);
                    Monster monster = Find(monsters, r.Monster);
                    data.Add(b.Archive, id + ".ftr", monster.Fighter);
                    for (int i = 0; i < monster.Attacks.Count; i++) data.Add(b.Archive, id + "_a" + (i + 1) + ".wpn", OwnedBy(monster.Attacks[i], id));
                    ids.Add(id);
                }
                b.Script.Text = WithArrivals(b.Script.Text, extra, ids, monsters);
            }
        }

        private const double FullWaves = 0.3, LaterWaves = 0.55;

        // Health of everybody the heroes have to fight, compared with the original game, for each chapter
        // (port, sewers and museum, city, laboratory). Some battles end before all waves have come, the more so the more there
        // are: what reinforcements add beyond 30% of the original health counts for about half.
        public static double[] HealthRatios(GameData data, Profile profile)
        {
            var before = new double[4];
            var after = new double[4];
            var waves = new double[4];
            Dictionary<string, Monster> monsters = Monsters(data);
            foreach (Battle b in Battle.All(data, monsters))
            {
                int chapter = Math.Max(0, b.Chapter - 2);
                foreach (Fighter f in b.Enemies)
                {
                    string now;
                    before[chapter] += f.Health;
                    after[chapter] += f.Monster != null && profile.Monsters.TryGetValue(Profile.Key(b.Level, f.Id), out now)
                        ? Find(monsters, now).Health : f.Health;
                }
                foreach (Reinforcement r in profile.Reinforcements)
                    if (r.Level.Equals(b.Level, StringComparison.OrdinalIgnoreCase)) waves[chapter] += Find(monsters, r.Monster).Health;
            }
            for (int i = 0; i < before.Length; i++)
            {
                double full = Math.Min(waves[i], before[i] * FullWaves);
                after[i] = (after[i] + full + (waves[i] - full) * LaterWaves) / before[i];
            }
            return after;
        }

        private static Monster Find(Dictionary<string, Monster> monsters, string name)
        {
            Monster m;
            if (!monsters.TryGetValue(name, out m)) throw new InvalidDataException("Unknown monster in the settings: " + name);
            return m;
        }

        private static string OwnedBy(string weapon, string id)
        {
            return OwnerLine.Replace(weapon, m => m.Groups[1].Value + id + m.Groups[3].Value);
        }

        private static void Replace(GameData data, Battle battle, Fighter fighter, Monster monster)
        {
            // Some monsters have orders (whom to attack first, what to guard). Their replacement gets the same.
            string orders = "";
            foreach (Match m in Orders.Matches(Blank(fighter.File.Original))) orders += "\r\n    " + m.Value;
            string text = monster.Fighter;
            if (orders.Length > 0)
                foreach (Match m in GameData.Include.Matches(text))
                    if (m.Groups[1].Value.StartsWith("ft_", StringComparison.OrdinalIgnoreCase))
                    {
                        text = text.Insert(m.Index + m.Length, orders);
                        break;
                    }
            fighter.File.Text = text;

            List<ScriptFile> weapons = WeaponsOf(data, battle.Archive, fighter.Id);
            for (int i = 0; i < Math.Max(weapons.Count, monster.Attacks.Count); i++)
            {
                if (i >= monster.Attacks.Count) weapons[i].Removed = true;
                else if (i < weapons.Count) weapons[i].Text = OwnedBy(monster.Attacks[i], fighter.Id);
                else data.Add(battle.Archive, fighter.Id.ToLowerInvariant() + "_x" + (i + 1) + ".wpn", OwnedBy(monster.Attacks[i], fighter.Id));
            }
        }

        // Written the way the game's own scripts do it.
        private static string WithArrivals(string text, List<Reinforcement> extra, List<string> ids, Dictionary<string, Monster> monsters)
        {
            var declare = new StringBuilder();
            var reset = new StringBuilder();
            var appear = new StringBuilder();
            for (int i = 0; i < extra.Count; i++)
            {
                Reinforcement r = extra[i];
                string flag = "app_extra" + (i + 1);
                declare.Append("\r\nint " + flag + ";");
                reset.Append("\r\n    DisableObject(\"" + ids[i] + "\");\r\n    " + flag + " = 0;");
                appear.Append("\r\n    if(turnNo >= " + r.Turn + ")\r\n    if(" + flag + " == 0)\r\n    {");
                int size = Find(monsters, r.Monster).Size;
                for (int dx = 0; dx < size; dx++)
                    for (int dy = 0; dy < size; dy++) appear.Append("\r\n        if(AIFreeTile(" + (r.X + dx) + "," + (r.Y + dy) + "))");
                appear.Append("\r\n        {\r\n            EnableObject(\"" + ids[i] + "\");\r\n            AIEnemyAppear(\"" + ids[i] + "\", "
                    + r.FromX + ", " + r.FromY + ", " + r.X + ", " + r.Y + ");\r\n            " + flag + " = 1;\r\n        };\r\n    };\r\n");
            }

            int close = BodyEnd(text, "CombatEnemiesAppear");
            text = close < 0
                ? text.TrimEnd() + "\r\n\r\nfunction CombatEnemiesAppear()\r\n{" + appear + "};\r\n"
                : text.Insert(close, appear.ToString());
            close = BodyEnd(text, "restore");
            if (close < 0) throw new InvalidDataException("Unexpected battle script.");
            text = text.Insert(close, reset + "\r\n");
            Match top = Regex.Match(text, @"^#inherit[^\r\n]*", RegexOptions.Multiline);
            return text.Insert(top.Index + top.Length, "\r\n" + declare);
        }

        // Position of the brace that ends a function, or -1.
        private static int BodyEnd(string text, string function)
        {
            string plain = Blank(text);
            Match start = Regex.Match(plain, @"\bfunction\s+" + function + @"\s*\(\s*\)\s*\{");
            if (!start.Success) return -1;
            int depth = 1;
            for (int i = start.Index + start.Length; i < plain.Length; i++)
            {
                if (plain[i] == '{') depth++;
                if (plain[i] == '}' && --depth == 0) return i;
            }
            return -1;
        }
    }
}
