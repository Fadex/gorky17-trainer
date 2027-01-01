using System;
using System.Collections.Generic;
using System.Linq;

namespace Gorky17Trainer
{
    // Shuffles the ordinary monsters between battles and sends new reinforcements.
    //
    // Two settings from 0 to 100 say how hard it gets; 30 is meant to be challenging but fair, 50 is beyond that.
    // - Strength: monsters are replaced by weaker (0), similar (50) or much stronger (100) ones, as far as there are any.
    // - Arrivals: from no new reinforcements (0) over small groups in half of the battles (30) and bigger, more menacing
    //   ones in eight of ten (50) to every battle, often with two groups (100).
    //   The limits for health and numbers grow with both.
    //
    // - A monster is replaced by one of similar strength, and each battle keeps about its original strength in all.
    // - One that attacks from afar is only replaced by another that does, so no battle loses its shooters.
    // - Garcia is in a league of its own among those: it mostly keeps its place and seldom takes that of another.
    // - The health of all monsters in a chapter has a limit (reinforcements included, but for boss and soldier fights).
    //   LootRandomizer adds bullets where it is above the original.
    // - Big monsters (2 x 2 squares) only stand where they fit and from where they can reach the heroes.
    // - Original reinforcements come a little earlier or later. New ones come as a group (see Shape), weak kinds early
    //   in the game and strong ones late, never as harmless bullet sponges. They use an entrance an original monster of
    //   the battle uses, or an open side of the battlefield, and never step out right next to the heroes' start.
    // - Fights against soldiers only get more soldiers of the same kind, under the same option as bosses.
    // - In the port a single Garcia is worth a group and may come alone.
    // - The invisible monster is the most feared one, whatever its health and damage say. It is never replaced. From the
    //   museum on it may take another's place (one per battle) or come in groups of two or three. Before that, a single
    //   one may turn up late in a battle that drags on.
    // - Some are picked more or less often than their strength alone would have it (see Favours), so none is everywhere
    //   and none disappears.
    // - The harvester is rare in the original game, so it is a favourite here: it takes the place of others more often, and
    //   from the museum on one or two may come as rare, hard reinforcements.
    // - The one battle against invisible ones only gets more of those, early and many (see Haunt), on top of the rest.
    internal sealed class BattleRandomizer
    {
        private const string Unseen = "invisible", Dog = "hound", Sphinx = "sphinx", Garcia = "garcia", Harvester = "harvester";

        public int Share = 100;         // percent of monsters that may be replaced
        public int Strength = 30;       // of the replacements, 0 to 100; 50 = each like the original one, 30 = as strong in all
        public int Arrivals = 30;       // how many and how strong new reinforcements are, 0 to 100
        public bool Bosses;             // boss and soldier fights get reinforcements too, as often as the others

        private const int MaxEnemies = 9;       // the most any original battle has
        private const int MaxSoldiers = 12;     // the crossing already has eight; the game's own lists have room for far more
        private const double Reach = 0.5, FarReach = 0.7;       // how much stronger or weaker a replacement may be, as a logarithm
        private const int Tries = 400, WaveTries = 60;
        private const int HeroDistance = 4;
        private const double Crowded = 1.2;     // makes up for ordinary battles that have no room for a group
        private const double LurkChance = 0.24; // for a late invisible one in an early battle, likewise
        private const int MostAlike = 3;        // of a kind in one battle, unless the original has more; soldiers do not count
        private const int MostUnseen = 3;       // in one battle, but for the one of their own
        private const double Harvest = 0.11;    // of the groups from the museum on
        private const double Haunting = 9;      // more of them there with Arrivals at 30, which makes 14
        private const double Most = 1.10, Least = 0.92;     // health of a chapter's ordinary monsters

        // -1 to 1: weaker or stronger replacements
        private double Tougher { get { return Strength / 50.0 - 1; } }

        // The battle against the clock stays light, and the lighter the more health all enemies get.
        private const double TimedTougher = -0.8;
        private double timedHealth;     // most of the original health it may have
        private double TougherIn(Battle b) { return b.Timed ? Math.Min(TimedTougher, Tougher) : Tougher; }
        private static bool CostsTurns(Monster m) { return m.Name == Monster.Freezer || m.Name == Unseen || m.Name == "needle"; }
        // The chance of new reinforcements, the same in every kind of battle: 5 in 10 at 30, 8 in 10 at 50, all at 100
        private double Chance
        {
            get { return Arrivals <= 30 ? Arrivals / 60.0 : Arrivals <= 50 ? 0.5 + (Arrivals - 30) * 0.015 : 0.8 + (Arrivals - 50) * 0.004; }
        }
        // 0 to 1: from the small, weaker groups up to 30 to the bigger, more menacing ones at 50
        private double Force { get { return Math.Max(0, Math.Min(1, (Arrivals - 30) / 20.0)); } }
        // 0 to 1: how far reinforcements go beyond the middle setting
        private double Flood { get { return Math.Max(0, Arrivals / 50.0 - 1); } }

        // How much likelier some are to be picked than their strength alone would make them, to keep the mix varied.
        // High settings favour strong monsters anyway, so there the extra chances fade.
        private static readonly Dictionary<string, double> Favours = new Dictionary<string, double>
        {
            { Harvester, 5.8 }, { "lilith", 5 }, { "needle", 4 }, { Monster.Freezer, 4.2 }, { "jetelmer", 4 }, { "paingod", 0.75 }, { "rc28", 0.6 }, { "hornet", 0.7 }, { "squeaker", 2.2 }, { "fang", 0.55 }, { Dog, 0.33 }
        };

        private double Favour(Monster m)
        {
            double favour;
            if (!Favours.TryGetValue(m.Name, out favour)) return 1;
            return favour <= 1 ? favour : Math.Pow(favour, Math.Max(0, Math.Min(1, 1 - (Strength - 30) / 40.0)));
        }

        // Whether this battle may have so many of a kind
        private static bool Fits(Battle b, Monster m, int count)
        {
            return count <= MostAlike || count <= b.Enemies.FindAll(e => string.Equals(e.Class, m.Name, StringComparison.OrdinalIgnoreCase)).Count;
        }

        private static int Of(Dictionary<Monster, int> used, Monster m)
        {
            int n;
            used.TryGetValue(m, out n);
            return n;
        }

        // Counts those that always stay as they are.
        private void CountFixed(Battle b, Dictionary<Monster, int> used)
        {
            Monster m;
            foreach (Fighter f in b.Enemies)
                if (f.Monster == null && f.Class != null && troops.TryGetValue(f.Class, out m)) Count(used, m);
        }

        private Random random;
        private Dictionary<string, Monster> troops;
        private List<Monster> pool;

        public static void Clear(Profile profile)
        {
            profile.Monsters.Clear();
            profile.Arrivals.Clear();
            profile.Reinforcements.Clear();
        }

        // What one battle becomes
        private sealed class Plan
        {
            public Battle Battle;
            public readonly Dictionary<Fighter, Monster> Cast = new Dictionary<Fighter, Monster>();
            public readonly List<Reinforcement> Extra = new List<Reinforcement>();
            public Shape Shape;
            public bool Lurks;              // a late invisible one is wanted
            public Shape Second;            // another group, some turns after the first
            public int Before, After;       // total health, without reinforcements in boss and soldier fights
        }

        public void Run(GameData data, Profile profile, Random source)
        {
            random = source;
            timedHealth = Math.Max(0.8, Math.Min(1, 110.0 / (100 + profile.HealthPercent)));
            Clear(profile);
            Dictionary<string, Monster> monsters = BattleFeature.Monsters(data);
            troops = monsters;
            pool = new List<Monster>(monsters.Values).FindAll(m => !m.Soldier);
            pool.Sort((a, b) => string.CompareOrdinal(a.Name, b.Name));

            var chapters = new SortedDictionary<int, List<Battle>>();
            foreach (Battle b in Battle.All(data, monsters))
            {
                if (!b.Enemies.Exists(e => e.Monster != null) && !(Bosses && b.Special)) continue;
                int chapter = b.Chapter == 2 ? 3 : b.Chapter;      // the sewers are a single battle
                List<Battle> list;
                if (!chapters.TryGetValue(chapter, out list)) chapters[chapter] = list = new List<Battle>();
                list.Add(b);
            }
            foreach (List<Battle> chapter in chapters.Values)
                foreach (Plan plan in PlanChapter(chapter))
                {
                    if (plan.Battle.Haunted) Haunt(plan);
                    Store(plan, profile);
                }
        }

        private List<Plan> PlanChapter(List<Battle> battles)
        {
            var plans = new List<Plan>();
            foreach (Battle b in battles)
            {
                if (b.Haunted)
                {
                    plans.Add(PlanBattle(b, Shape.None, Shape.None, false));
                    continue;
                }
                bool wave = !b.NoArrivals && (!b.Special || Bosses) && random.NextDouble() < Chance * (b.Special ? 1 : Crowded);
                bool lurks = Early(b) && !b.NoArrivals && (!b.Special || Bosses) && random.NextDouble() < Arrivals / 50.0 * LurkChance;
                bool second = wave && b.Soldiers == null && random.NextDouble() < 0.7 * Flood;
                plans.Add(PlanBattle(b, wave ? RollShape(b) : Shape.None, second ? RollShape(b) : Shape.None, lurks));
            }
            double miss = Miss(plans);
            for (int step = 1; miss > 0 && step < 4000; step++)
            {
                // One battle at a time is planned anew if that brings the chapter closer to the wanted health.
                int i = random.Next(plans.Count);
                Plan old = plans[i];
                bool fewer = step % 300 == 0;
                if (fewer)
                {
                    // Too many visitors for this chapter: one group less, second ones first.
                    List<Plan> visited = plans.FindAll(p => p.Second != Shape.None && !p.Battle.Special);
                    if (visited.Count == 0) visited = plans.FindAll(p => p.Shape != Shape.None && !p.Battle.Special);
                    if (visited.Count == 0) continue;
                    old = visited[random.Next(visited.Count)];
                    i = plans.IndexOf(old);
                }
                plans[i] = PlanBattle(battles[i], fewer && old.Second == Shape.None ? Shape.None : old.Shape, fewer ? Shape.None : old.Second, old.Lurks);
                double now = Miss(plans);
                if (now < miss || fewer) miss = now;
                else plans[i] = old;
            }
            return plans;
        }

        private double Miss(List<Plan> plans)
        {
            double before = 0, after = 0;
            foreach (Plan p in plans) { before += p.Before; after += p.After; }
            // Early on, with few weapons, the settings go less far.
            int chapter = plans[plans.Count - 1].Battle.Chapter;
            double share = chapter == 1 ? 0.65 : chapter == 3 ? 0.85 : 1;
            double most = Most + share * (0.5 * Math.Max(0, Tougher) + 0.15 + 0.2 * Force + 0.9 * Flood), least = Least + 0.3 * Math.Min(0, Tougher);
            return Math.Max(0, Math.Max(after / before - most, least - after / before));
        }

        private Plan PlanBattle(Battle b, Shape shape, Shape second, bool lurks)
        {
            List<Fighter> cast = b.Enemies.FindAll(e => e.Monster != null);
            var big = new HashSet<Fighter>(cast.FindAll(f => f.Monster.Size == 2 || CanGrow(b, f)));
            Plan plan = null;
            var used = new Dictionary<Monster, int>();
            for (int i = 0; i < Tries && plan == null; i++) plan = Recast(b, cast, big, used);
            if (plan == null)
            {
                // Nothing fits: these stay as they are.
                plan = new Plan { Battle = b };
                used.Clear();
                CountFixed(b, used);
                foreach (Fighter f in cast)
                {
                    plan.Cast[f] = f.Monster;
                    plan.Before = plan.After += f.Monster.Health;
                    Count(used, f.Monster);
                }
            }
            plan.Lurks = lurks;
            if (shape != Shape.None)
                for (int i = 0; i < 2 * WaveTries; i++)
                    if (AddWave(plan, i < WaveTries ? shape : Shape.Pair, false, new Dictionary<Monster, int>(used))) break;
            if (second != Shape.None && plan.Extra.Count > 0)
            {
                foreach (Reinforcement r in plan.Extra) Count(used, troops[r.Monster]);
                for (int i = 0; i < 2 * WaveTries; i++)
                    if (AddWave(plan, i < WaveTries ? second : Shape.Pair, true, new Dictionary<Monster, int>(used))) break;
            }
            if (lurks) AddWave(plan, Shape.Lurker, false, used);
            return plan;
        }

        private Plan Recast(Battle b, List<Fighter> cast, HashSet<Fighter> big, Dictionary<Monster, int> used)
        {
            var plan = new Plan { Battle = b };
            used.Clear();
            CountFixed(b, used);
            if (cast.Count == 0) return plan;
            double before = 0, after = 0, aim = 0, tougher = TougherIn(b), more = Math.Exp(0.4 * tougher);
            int narrow = 0;
            foreach (Fighter f in cast)
            {
                Predicate<Monster> suits = m => (m.Ranged || !f.Monster.Ranged) && (!f.Later || Welcome(b, m)) && !(b.Timed && CostsTurns(m));
                double power = tougher == 0 ? f.Monster.Power : Within(f.Monster, more, big.Contains(f), suits);
                // Few are small and weak, so in their place the choice goes further, or the battle would always be the same.
                bool few = pool.FindAll(m => m.Name != Unseen && (m.Size == 1 || big.Contains(f)) && suits(m) && Math.Abs(Math.Log(m.Power / power)) <= Reach).Count < 3;
                if (few) narrow++;
                // With the balance rules on top, about nine in ten Garcias stay.
                bool stays = f.Monster.Name == Unseen || (f.Monster.Name == Garcia && random.NextDouble() < 0.5);
                Monster now = !stays && random.Next(100) < Share
                    ? Pick(b, power, f.Monster, big.Contains(f), used, suits, few)
                    : f.Monster;
                Count(used, now);
                plan.Cast[f] = now;
                plan.Before += f.Monster.Health;
                plan.After += now.Health;
                before += f.Monster.Power;
                after += now.Power;
                aim += stays ? f.Monster.Power : f.Monster.Power * (100 - Share) / 100 + power * Share / 100;
            }
            foreach (var u in used)
                if (!Fits(b, u.Key, u.Value)) return null;
            double health = plan.After / (double)plan.Before, strength = after / aim;
            if (b.Timed && health > timedHealth) return null;
            bool loose = narrow * 2 > cast.Count;
            return health < 0.8 * Math.Min(1, more) || health > (loose ? 1.35 : 1.25) * Math.Max(1, more * more)
                || strength < 0.85 || strength > (loose ? 1.35 : 1.2) ? null : plan;
        }

        // The strength wanted instead of a monster's own, as far as there are monsters like that.
        private double Within(Monster original, double more, bool bigFits, Predicate<Monster> suits)
        {
            double low = original.Power, high = low;
            foreach (Monster m in pool)
                if (m.Name != Unseen && (m.Size == 1 || bigFits) && suits(m))
                {
                    low = Math.Min(low, m.Power);
                    high = Math.Max(high, m.Power);
                }
            return Math.Max(low, Math.Min(high, original.Power * more));
        }

        // The port and the sewers
        private static bool Early(Battle b) { return b.Chapter < 3; }

        // Whether a monster makes a good reinforcement here. The reverend insect is nasty enough where it stands.
        // Hounds are quick, and early on a sphinx is a threat too.
        private static bool Welcome(Battle b, Monster m) { return (m.Menacing && m.Name != Monster.Freezer) || m.Name == Dog || (m.Name == Sphinx && Early(b)); }

        // How a group arrives: two or three at once, three one after the other, four light ones at once, or two or
        // three invisible ones at once. The lurker is a single invisible one that comes late, the loner a Garcia in the port,
        // the reapers are one or two harvesters.
        private enum Shape { None, Pair, Trio, Relay, Swarm, Unseen, Lurker, Loner, Reapers }

        private Shape RollShape(Battle b)
        {
            // The stronger the setting, the fewer pairs
            double pair = 0.55 - 0.4 * Force, n = random.NextDouble();
            if (b.Soldiers != null) return n < pair ? Shape.Pair : random.Next(2) == 0 ? Shape.Trio : Shape.Relay;
            if (b.Chapter == 1 && !b.Boss && random.NextDouble() < (0.6 - 0.3 * Force) * (1 - Flood)) return Shape.Loner;
            if (!Early(b) && random.NextDouble() < 0.15 + 0.07 * Force) return Shape.Unseen;
            if (!Early(b) && random.NextDouble() < Harvest) return Shape.Reapers;
            if (n < pair) return Shape.Pair;
            return random.NextDouble() < 0.35 - 0.15 * b.Progress ? Shape.Swarm : random.Next(2) == 0 ? Shape.Relay : Shape.Trio;
        }

        // The strength of new reinforcements grows steadily through the game: from sphinxes and hounds to the likes of
        // Lucy and the Sister of Mercy, for the light ones from hounds to cutterpills.
        private double Wanted(Battle b, bool light)
        {
            double more = 0.85 + 0.27 * Force + 0.23 * Flood;
            return light ? Math.Min(42, 28 * more * Math.Pow(1.5, b.Progress)) : Math.Min(78, 32 * more * Math.Pow(2.4, b.Progress));
        }

        private Monster PickNew(Battle b, bool light, Dictionary<Monster, int> used)
        {
            double power = Wanted(b, light);
            return Draw(m =>
            {
                double off = Math.Log(m.Power / power);
                if (m.Name == Unseen || !Welcome(b, m) || !Fits(b, m, Of(used, m) + 1) || (light && m.Health > 50) || Math.Abs(off) > (light ? 0.3 : 0.45)) return 0;
                int n;
                used.TryGetValue(m, out n);
                return Math.Exp(-off * off / 0.06) * Math.Pow(0.5, n) * Math.Min(1, Favour(m));
            });
        }

        private bool AddWave(Plan plan, Shape shape, bool second, Dictionary<Monster, int> used)
        {
            Battle b = plan.Battle;
            int size = shape == Shape.Lurker || shape == Shape.Loner ? 1 : shape == Shape.Swarm ? 4 : shape == Shape.Pair ? 2
                : shape == Shape.Reapers ? random.Next(1, 3)
                : shape == Shape.Unseen ? (random.NextDouble() < 0.3 + 0.4 * Force ? 3 : 2) : 3;
            if ((shape == Shape.Pair || shape == Shape.Trio || shape == Shape.Relay) && random.NextDouble() < 0.35 * Force + 0.35 * Flood) size++;
            if (size > (b.Soldiers != null ? MaxSoldiers : MaxEnemies + (int)Math.Round(Force + 2 * Flood)) - b.Enemies.Count - plan.Extra.Count) return false;
            Monster unseen = shape == Shape.Unseen || shape == Shape.Lurker ? pool.Find(m => m.Name == Unseen) : null;
            if (unseen != null)
            {
                int there;
                used.TryGetValue(unseen, out there);
                if (there + size > MostUnseen) return false;
            }

            var wave = new List<Monster>();
            bool alike = shape == Shape.Swarm || random.Next(2) == 0;
            for (int i = 0; i < size; i++)
            {
                Monster like = alike && i > 0 && Fits(b, wave[0], Of(used, wave[0]) + 1) ? wave[0] : null;
                Monster m = b.Soldiers != null ? troops[b.Soldiers] : shape == Shape.Loner ? troops[Garcia] : shape == Shape.Reapers ? troops[Harvester]
                    : unseen ?? like ?? PickNew(b, shape == Shape.Swarm, used);
                if (m == null || (!m.Soldier && !Fits(b, m, Of(used, m) + 1))) return false;
                Count(used, m);
                wave.Add(m);
            }
            int all = 0, more = 0;
            foreach (Fighter f in b.Enemies) all += f.Health;
            foreach (Monster m in wave) more += m.Health;
            if (more > Math.Max(220 + 100 * b.Progress, 0.6 * all) * (1 + 0.2 * Force + 0.3 * Flood)) return false;

            // Everyone gets squares of their own, as some may arrive in the same turn.
            int first = shape == Shape.Lurker ? random.Next(7, 10) : second ? random.Next(6, 9) : shape == Shape.Relay ? random.Next(2, 5) : random.Next(3, 6);
            var arrivals = new List<Reinforcement>();
            var free = new[] { null, new List<Arrival>(Entrances(b, 1)), new List<Arrival>(Entrances(b, 2)) };
            foreach (Monster m in wave)
            {
                if (free[m.Size].Count == 0) return false;
                Arrival at = free[m.Size][random.Next(free[m.Size].Count)];
                for (int s = 1; s <= 2; s++)
                    free[s].RemoveAll(a => a.X < at.X + m.Size && at.X < a.X + s && a.Y < at.Y + m.Size && at.Y < a.Y + s);
                arrivals.Add(new Reinforcement
                {
                    Level = b.Level, Monster = m.Name, Turn = first + (shape == Shape.Relay ? arrivals.Count : 0),
                    FromX = at.FromX, FromY = at.FromY, X = at.X, Y = at.Y
                });
            }
            plan.Extra.AddRange(arrivals);
            if (second) plan.Second = shape;
            else if (shape != Shape.Lurker) plan.Shape = shape;
            if (!b.Special) plan.After += more;
            return true;
        }

        // Groups of invisible ones in turns 2 to 5, from all sides. The first, biggest one always comes in turn 2, or the
        // battle could be over before.
        private void Haunt(Plan plan)
        {
            Battle b = plan.Battle;
            if (Arrivals == 0) return;
            int size = Math.Max(2, (int)(Haunting * Math.Pow(Arrivals / 30.0, 0.6) + random.NextDouble()));
            int groups = Math.Min(4, size / 2);
            var free = Entrances(b, 1).FindAll(a => !b.Enemies.Exists(e => e.X == a.X && e.Y == a.Y));
            for (int i = 0; i < size && free.Count > 0; i++)
            {
                Arrival at = free[random.Next(free.Count)];
                free.RemoveAll(a => a.X == at.X && a.Y == at.Y);
                plan.Extra.Add(new Reinforcement
                {
                    Level = b.Level, Monster = Unseen, Turn = 2 + i % groups,
                    FromX = at.FromX, FromY = at.FromY, X = at.X, Y = at.Y
                });
            }
        }

        private static void Count(Dictionary<Monster, int> used, Monster m)
        {
            int n;
            used.TryGetValue(m, out n);
            used[m] = n + 1;
        }

        // A suitable monster of about the given strength; the original one and those already present are less likely.
        private Monster Pick(Battle b, double power, Monster original, bool bigFits, Dictionary<Monster, int> used, Predicate<Monster> suits, bool further)
        {
            return Draw(m =>
            {
                double off = Math.Log(m.Power / power);
                if ((m.Size == 2 && !bigFits) || Math.Abs(off) > (further ? FarReach : Reach) || !suits(m)) return 0;
                int n;
                used.TryGetValue(m, out n);
                bool unseen = m.Name == Unseen;
                if (unseen && (Early(b) || n > 0)) return 0;
                if (Tougher > 0 && !b.Timed)
                {
                    if (unseen) off *= 1 - Tougher;             // stronger than it looks
                    else if (m != original && !Welcome(b, m)) off += (off < 0 ? -1 : 1) * 0.5 * Tougher;    // and these are weaker
                }
                return Math.Exp(-off * off / (further ? 0.25 : 0.08)) * Math.Pow(0.5, n) * Favour(m) * (Early(b) && Math.Abs(off) > Reach ? 0.35 : 1) * (m.Name == Harvester ? 1 : m == original || unseen ? 0.25 : m.Name == Garcia && original.Ranged ? 0.08 : 1);
            }) ?? original;
        }

        // Any monster, each as likely as its weight says; null if none has any.
        private Monster Draw(Func<Monster, double> weight)
        {
            double[] weights = pool.ConvertAll(m => weight(m)).ToArray();
            double total = weights.Sum();
            double at = random.NextDouble() * total;
            for (int i = 0; i < pool.Count; i++)
            {
                if (weights[i] <= 0) continue;
                at -= weights[i];
                if (at < 0) return pool[i];
            }
            return null;
        }

        // Whether a small monster's place also has room for a big one. The game's own check for
        // reinforcements only covers the small monster's square, so those stay small.
        private static bool CanGrow(Battle b, Fighter f)
        {
            if (f.Later || !b.Free(f.X, f.Y, 2) || !b.Reachable(2)[f.X, f.Y]) return false;
            foreach (Fighter other in b.Enemies)
            {
                // Reserve room for the others growing as well.
                if (other != f && !other.Later && Math.Abs(other.X - f.X) < 2 && Math.Abs(other.Y - f.Y) < 2) return false;
                if (other != f && other.Monster == null && Near(other.X, other.Y, f, 3)) return false;
            }
            return !b.Heroes.Exists(h => Inside(h, f.X, f.Y)) && !b.Objects.Exists(o => Inside(o, f.X, f.Y));
        }

        private static bool Near(int x, int y, Fighter f, int reach) { return Math.Abs(x - f.X) < reach && Math.Abs(y - f.Y) < reach; }
        private static bool Inside(int[] p, int x, int y) { return p[0] >= x && p[0] <= x + 1 && p[1] >= y && p[1] <= y + 1; }

        private readonly Dictionary<string, List<Arrival>> entrances = new Dictionary<string, List<Arrival>>();

        // Where a monster of this size can step into the battle.
        private List<Arrival> Entrances(Battle b, int size)
        {
            List<Arrival> result;
            if (!entrances.TryGetValue(b.Level + size, out result)) entrances[b.Level + size] = result = FindEntrances(b, size);
            return result;
        }

        private static List<Arrival> FindEntrances(Battle b, int size)
        {
            var result = new List<Arrival>();
            bool[,] reachable = b.Reachable(size);
            foreach (Arrival a in b.Entrances) Offer(b, size, reachable, a, result);

            // open sides: free squares at the edge and a free way further in
            for (int depth = 0; depth <= 2; depth++)
            {
                for (int y = 0; y < b.Height; y++)
                {
                    if (Way(b, size, 0, y, depth, y)) Offer(b, size, reachable, new Arrival { FromX = -3, FromY = y, X = depth, Y = y }, result);
                    int right = b.Width - size;
                    if (Way(b, size, right - depth, y, right, y))
                    Offer(b, size, reachable, new Arrival { FromX = b.Width + 1, FromY = y, X = right - depth, Y = y }, result);
                }
                for (int x = 0; x < b.Width; x++)
                {
                    if (Way(b, size, x, 0, x, depth)) Offer(b, size, reachable, new Arrival { FromX = x, FromY = -3, X = x, Y = depth }, result);
                    int bottom = b.Height - size;
                    if (Way(b, size, x, bottom - depth, x, bottom))
                    Offer(b, size, reachable, new Arrival { FromX = x, FromY = b.Height + 1, X = x, Y = bottom - depth }, result);
                }
            }
            if (result.Count == 0 && (b.Shaft || b.Haunted))
            {
                // Closed all around: over the edge of the platform, or along the walls of the room.
                for (int y = 0; y < b.Height; y++)
                {
                    int left = 0, right = b.Width - size;
                    while (left < b.Width && !b.Free(left, y, size)) left++;
                    while (right >= 0 && !b.Free(right, y, size)) right--;
                    if (left >= right) continue;
                    Offer(b, size, reachable, new Arrival { FromX = left - 4, FromY = y, X = left, Y = y }, result);
                    Offer(b, size, reachable, new Arrival { FromX = right + 4, FromY = y, X = right, Y = y }, result);
                }
                for (int x = 0; b.Haunted && x < b.Width; x++)
                {
                    int top = 0, bottom = b.Height - size;
                    while (top < b.Height && !b.Free(x, top, size)) top++;
                    while (bottom >= 0 && !b.Free(x, bottom, size)) bottom--;
                    if (top >= bottom) continue;
                    Offer(b, size, reachable, new Arrival { FromX = x, FromY = top - 4, X = x, Y = top }, result);
                    Offer(b, size, reachable, new Arrival { FromX = x, FromY = bottom + 4, X = x, Y = bottom }, result);
                }
            }
            return result;
        }

        private static bool Way(Battle b, int size, int x1, int y1, int x2, int y2)
        {
            for (int x = x1; x <= x2; x++)
                for (int y = y1; y <= y2; y++)
                    if (!b.Free(x, y, size)) return false;
            return true;
        }

        private static void Offer(Battle b, int size, bool[,] reachable, Arrival a, List<Arrival> result)
        {
            if (!b.Free(a.X, a.Y, size) || !reachable[a.X, a.Y]) return;
            foreach (int[] h in b.Heroes)
                if (Math.Max(Math.Abs(h[0] - a.X), Math.Abs(h[1] - a.Y)) < HeroDistance) return;
            if (b.Objects.Exists(o => Inside(o, a.X, a.Y))) return;
            foreach (Fighter f in b.Enemies)
            {
                // Some bosses never leave their place.
                if (f.Rooted && a.X > f.X - size && a.X < f.X + 2 && a.Y > f.Y - size && a.Y < f.Y + 2) return;
                // Two arriving in the same turn must not head for the same squares.
                if (f.Later && Near(a.X, a.Y, f, 4)) return;
            }
            result.Add(a);
        }

        private void Store(Plan plan, Profile profile)
        {
            foreach (var p in plan.Cast)
                if (p.Value != p.Key.Monster) profile.Monsters[Profile.Key(plan.Battle.Level, p.Key.Id)] = p.Value.Name;
            foreach (Fighter f in plan.Battle.Enemies)
            {
                if (!f.Later || f.Turn < 2) continue;
                int turn = Math.Max(2, f.Turn + random.Next(-1, 3));
                if (turn != f.Turn) profile.Arrivals[Profile.Key(plan.Battle.Level, f.Id)] = turn;
            }
            profile.Reinforcements.AddRange(plan.Extra);
        }
    }
}
