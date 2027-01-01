using System;
using System.Collections.Generic;

namespace Gorky17Trainer
{
    // Decides which weapons, ammunition, grenades and armor the chests hold. Quest items stay, and so does healing
    // unless there is to be more of it.
    //
    // - The weapons are those of the original chests in other places, except the third dart gun: nothing turns up
    //   more often than in the original game, and less often if one of the main three starts with one. Better chests
    //   tend to get better weapons.
    // - Everyone of the main three should get a pistol and a rifle: the chests hold those they do not start with, spread
    //   over the first half of the game and never in a chest that is easy to miss.
    // - The rocket launcher always comes before the city, in a chest that is not easy to miss, as the hotel door
    //   needs it (see LootFeature). Its original chest gets another heavy weapon, which opens the door as well.
    // - The shotgun moves too, if wanted: Ovitz then mostly finds another gun in the plank scene in the port, rather a
    //   good one. If none of the main three starts with a gun for bullets it is one of those, as an explosive in the
    //   port needs a shot.
    // - The laboratory has only a few fights left, so good weapons are wasted there. The blaster and the ion rifle never
    //   end up there, and one of them always turns up between the museum basement and the observatory, or now and then
    //   earlier. The blaster's original chest mostly gets a weapon with 200 damage, made for a single use, from a chest
    //   in the city.
    // - The ion rifle moves too, if wanted. Behind the boards in the factory there is then a
    //   weapon that needs no ammunition, one with 200 damage, or the rocket launcher, as rockets lie in the city anyway.
    // - The trunk of the car in the garage takes part, if wanted. It mostly gets a weapon with 200 damage, otherwise one
    //   that needs no ammunition or, now and then, the rocket launcher, like the place behind the boards. The attracting
    //   device from there goes to a chest before the laboratory.
    // - A weapon that needs ammunition always has some in the same chest. Next to one that needs none there is none.
    // - Ammunition only appears for weapons found in an earlier part of the game or in the same chest.
    // - Every such weapon gets more ammunition in each later chapter, and never waits long for it.
    // - Bullets are common: each chapter has about the firepower of the original game in ammunition for the ordinary
    //   guns, and about two thirds of its rifle rounds or more. Napalm, rockets and darts are scarce: one stack of each per
    //   chapter, besides the one that comes with the weapon. The earlier the weapon, the more there is in all.
    // - All of this follows what the main three start with: ammunition is for the guns they carry, more of a kind
    //   the more of them carry it, and bullets missing from their bags are made up for in the port.
    // - If the battles have more to shoot at than usual, or enemies more health than usual, there are more bullets as well.
    // - Throwing knives come on top, in chests with room for one more stack: about 42 in all with those among the
    //   other throwables. They start in the first chest, as the characters have to learn to throw them, and end
    //   with the museum, when they are no longer worth a turn.
    // - The axe and the baseball bat are always there by the end of the museum, on top in another chest if need be.
    // - Armor: the same eight pieces, but some trade places with a stack in a better or earlier chest. The best go to the
    //   best chests. One kevlar vest may turn up in the port now and then, the others from the museum on. Everyone gets
    //   something before the city, and the one from the laboratory mostly comes sooner.
    // - Scarce ammunition, if wanted, is the same run with smaller stacks, and a little more vodka and gasoline.
    internal sealed class LootRandomizer
    {
        public bool Armor = true;
        public bool Throwables = true;
        public bool FixedPlaces = true; // guns outside chests: the plank scene, the boards in the factory, the car trunk
        public bool Healing;            // a bit more of it
        public bool ScarceAmmo;         // every stack gives less

        private sealed class Gun
        {
            public string Class, Ammo;      // Ammo is null if the weapon never runs out
            public double Tier;             // usefulness, on the scale of Target()
            public int From = 1, Until = 11;    // phases it may appear in
            public bool Needed;             // never in a chest that is easy to miss, and at a phase chosen each time
            public bool Sure;               // never in a chest that is easy to miss
            public double Hurry;            // how strongly earlier phases are preferred
            public int Copies = 1;          // how many the chests hold
        }

        private static readonly Gun[] Guns =
        {
            // Worth, from experience: dart gun < Uzi < rifle < napalm = flame < rocket launcher. For the shocker and
            // the nitrogen thrower see Worth().
            new Gun { Class = DeviceGun, Tier = 3, From = 2, Until = 10 },      // for one use; only if the trunk takes part
            new Gun { Class = "cw_dartgun.s", Ammo = "ca_darts.s", Tier = 3.5, Copies = 2 },
            new Gun { Class = "cw_chaingun.s", Ammo = "ca_chaingun_ammo.s", Tier = 4, Copies = 2 },
            new Gun { Class = "cw_riffle.s", Ammo = "ca_riffleammo.s", Tier = 5, Copies = 0 },   // see AddSidearm
            new Gun { Class = ShotgunGun, Ammo = Shells, Tier = 5.5 },      // only if the plank scene takes part
            new Gun { Class = ShockerGun, Tier = 6, Copies = 2 },
            new Gun { Class = NitrogenGun, Tier = 7, From = 2, Copies = 2 },
            new Gun { Class = "cw_napalm_launcher.s", Ammo = "ca_napalm.s", Tier = 7 },
            new Gun { Class = "cw_flame_thrower.s", Tier = 7, Copies = 2 },
            new Gun { Class = "cw_rocket_launcher.s", Ammo = "ca_rockets.s", Tier = 7.5, From = 2, Until = 8, Needed = true },
            // The original gives it too late to enjoy; see also ChoosePrize.
            new Gun { Class = BlasterGun, Tier = 8, From = 5, Until = 10, Hurry = 0.5 },
            new Gun { Class = IonGun, Tier = 8.5, From = 5, Until = 10, Hurry = 0.3 }       // only if the boards take part
        };

        // Weapons that are not in a random slot but use ammunition.
        private static readonly Dictionary<string, string> OtherAmmo = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { "cw_pistol.s", "ca_pistolammo.s" }, { "cw_riffle.s", "ca_riffleammo.s" }, { "cw_shotgun.s", "ca_shotgun_ammo.s" }
        };
        // Chances
        private const double ShotgunStays = 0.2, IonStays = 0.2, DeviceStays = 0.2;
        private const double SuperBehindBoards = 0.25, SuperInTrunk = 0.8, SuperInLab = 0.75;
        private const double PrizeIsIon = 0.6, PrizeEarly = 0.1;
        // Not in the port. The nitrogen thrower comes late in the original game.
        private const double NitrogenLate = 0.6, FlameLate = 0.17, ShockerLate = 0.2;
        private const double FlameNext = 0.8;   // then it mostly lies in the sewers or the museum basement
        private const int FlameUntil = 6;       // phase: the museum. Everyone needs one by then, with very few exceptions
        private const int ShotgunPhase = 2;     // Ovitz finds it, with 12 shells, in the plank scene in the port

        // Rounds in one standard item.
        public static readonly Dictionary<string, int> Clips = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
        {
            { "ca_pistolammo.s", 6 }, { "ca_riffleammo.s", 6 }, { "ca_chaingun_ammo.s", 6 }, { "ca_shotgun_ammo.s", 4 },
            { "ca_darts.s", 5 }, { "ca_napalm.s", 3 }, { "ca_rockets.s", 3 }
        };
        // Most rounds one stack gives; bullets may go up to one and a half times this where they would run short.
        private static readonly Dictionary<string, int> Most = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
        {
            { "ca_pistolammo.s", 24 }, { "ca_riffleammo.s", 24 }, { "ca_chaingun_ammo.s", 24 }, { "ca_shotgun_ammo.s", 12 },
            { "ca_darts.s", 5 }, { "ca_napalm.s", 5 }, { "ca_rockets.s", 5 }
        };
        // How much of each kind is wanted.
        private static readonly Dictionary<string, double> Demand = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase)
        {
            { "ca_pistolammo.s", 1.4 }, { "ca_riffleammo.s", 3.8 }, { "ca_chaingun_ammo.s", 0.6 }, { "ca_shotgun_ammo.s", 1.4 },
            { "ca_darts.s", 0.7 }, { "ca_napalm.s", 1 }, { "ca_rockets.s", 1 }
        };
        private const string PistolGun = "cw_pistol.s", RifleGun = "cw_riffle.s", ShotgunGun = "cw_shotgun.s";
        private const string IonGun = "cw_ion_rifle.s", BlasterGun = "cw_blaster.s", DeviceGun = "cw_actracting_device.s";
        private const string FlameGun = "cw_flame_thrower.s", ShockerGun = "cw_shocker.s", NitrogenGun = "cw_nitrogen_thrower.s";
        private const double ShortShocker = 4, ShortNitrogen = 5;       // their worth if enemies lose only one turn
        private const string LabBlaster = "05l_blaster";    // the original one
        private const int SidearmsUntil = 7;    // phase: the museum with the old ship, about half of the game
        private const string Rifle = "ca_riffleammo.s", Pistol = "ca_pistolammo.s", Shells = "ca_shotgun_ammo.s";

        // Damage of one round of the ordinary guns, to compare amounts of different ammunition.
        internal static readonly Dictionary<string, int> Bullets = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
        {
            { "ca_pistolammo.s", 15 }, { Rifle, 25 }, { "ca_chaingun_ammo.s", 25 }, { "ca_shotgun_ammo.s", 30 }
        };
        private const double BulletShare = 1.1;     // of the original firepower, in every chapter, before BalanceBullets
        private const double RifleShare = 0.75;      // of the original rifle rounds, in every chapter, before BalanceBullets
        private const double EarlyShare = 0.7;      // of the original firepower, at any moment of the game

        private static readonly string[] Melee = { "cw_axe.s", "cw_baseball.s", "cw_crowbar.s" };
        private static readonly string[] Super = { "cw_missile.s", "cw_lighting_strike.s", "cw_energy_beam.s" };

        // From experience: knives very common (most come on top, see AddKnives), grenades uncommon, bottles a bit
        // rarer, the rest rare. A molotov is a flame thrower for one use.
        private sealed class Throwable
        {
            public string Class;
            public double Usual;        // about how many a run has
            public int Most;            // in one stack, unless the original has more of them there
            public int From, Until = 99;
            public bool Strong;
        }
        private static readonly Throwable[] Thrown =
        {
            new Throwable { Class = "cw_knife_throwing.s", Usual = 20, Most = 8, From = 1, Until = 8 },
            new Throwable { Class = "cw_grenade.s", Usual = 30, Most = 6, From = 1 },
            new Throwable { Class = "cw_vodka.s", Usual = 10, Most = 4, From = 1 },
            new Throwable { Class = "cw_gasoline.s", Usual = 10, Most = 4, From = 1 },
            new Throwable { Class = "cw_gas_grenade.s", Usual = 11, Most = 3, From = 3, Strong = true },
            new Throwable { Class = "cw_bomb_stun.s", Usual = 8, Most = 3, From = 2, Strong = true },
            new Throwable { Class = "cw_molotov.s", Usual = 9, Most = 3, From = 1, Strong = true },
            new Throwable { Class = "cw_time_bomb.s", Usual = 3, Most = 4, From = 4, Strong = true }
        };

        // What the original launcher's chest may hold instead.
        private static readonly string[] Heavy = { "cw_napalm_launcher.s", "cw_flame_thrower.s", "cw_blaster.s" };

        // Rounds in the whole game for a weapon found at the very start; proportionally less for a later one.
        private static readonly Dictionary<string, int> Scarce = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
        {
            { "ca_darts.s", 22 }, { "ca_napalm.s", 26 }, { "ca_rockets.s", 26 }
        };

        // Needed by the story: the rockets come with the one for the hotel door, a stun grenade gets Slavsky
        // out of his hut. The boards in the factory take a crowbar or an axe, and AddMelee makes sure of an axe.
        private static readonly HashSet<string> Locked = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "04c_rockets", "03mob_stun_bomb1"
        };

        // Last phase of the port, museum (with the sewers), city and laboratory.
        private static readonly int[] ChapterEnd = { 3, 8, 10, 11 };
        private const int LongestWait = 5;      // phases without new ammunition for an owned weapon

        private static int Chapter(int phase)
        {
            return Array.FindIndex(ChapterEnd, end => phase <= end);
        }

        private enum Kind { Other, Gun, Ammo, Melee, Super, Throwable, Armor }

        private sealed class Slot
        {
            public LootSlot Source;
            public Kind Kind;
            public string Class;
            public int Count;
            public int Left;        // how many of the items stay, if the new kind comes in smaller numbers; 0 = all
        }

        private List<Chest> chests;
        private Dictionary<Chest, List<Slot>> slots;
        private Dictionary<Slot, Gun> dealt;
        private int neededPhase;        // about when the rocket launcher should come this time
        private List<Gun> bag;          // the weapons to spread over the chests
        private const int AfterSewers = 5;      // phase: the basement with the stairs and monuments
        private string prize;           // the blaster or ion rifle, whichever comes by the middle of the game
        private int prizeFrom, prizeUntil;      // phases
        private bool shotgunStays, ionStays, deviceStays;    // this time, although they may move
        private bool flameNext;
        private readonly HashSet<string> late = new HashSet<string>(StringComparer.OrdinalIgnoreCase);  // weapons the port does not have
        private bool shortStun, shortFreeze;
        private List<string> startAmmo;
        private Dictionary<string, int> startGuns, startRounds;     // by ammunition: what the main three have now
        private Dictionary<string, int> usualGuns;                  // and in the original game
        private Dictionary<string, int> carriers;                   // by weapon: how many of the main three start with it
        private double[] health;        // of the monsters in each chapter, 1 = as in the original game
        private double missingBullets;  // firepower their bags have less than in the original game
        private Random random;

        public static void Clear(Profile profile)
        {
            profile.Loot.Clear();
            profile.ExtraLoot.Clear();
            profile.MoreLoot.Clear();
        }

        public void Run(GameData data, Profile profile, Random source)
        {
            random = source;
            shortStun = profile.ShortStun;
            shortFreeze = profile.ShortFreeze;
            chests = Chest.All(data).FindAll(c => FixedPlaces || !c.Loose);
            health = BattleFeature.HealthRatios(data, profile);
            // Crowds of reinforcements do not make bullets plentiful: beyond a point they grow less than the health.
            for (int i = 0; i < health.Length; i++) health[i] = Math.Min(health[i], 1.5 + 0.8 * (health[i] - 1.5));
            // Up to the usual setting of the health slider the bullets are enough as they are.
            double tougher = (100 + profile.HealthPercent) / (100.0 + Difficulty.All[Difficulty.Usual].Percent);
            if (tougher > 1)
                for (int i = 0; i < health.Length; i++) health[i] *= tougher;
            ReadStart(data, profile);
            bag = Weapons();
            shotgunStays = bag.Exists(g => g.Class == ShotgunGun) && random.NextDouble() < ShotgunStays;
            ionStays = bag.Exists(g => g.Class == IonGun) && random.NextDouble() < IonStays;
            deviceStays = bag.Exists(g => g.Class == DeviceGun) && random.NextDouble() < DeviceStays;
            ChoosePrize();
            late.Clear();
            if (random.NextDouble() < NitrogenLate) late.Add(NitrogenGun);
            if (random.NextDouble() < ShockerLate) late.Add(ShockerGun);
            if (random.NextDouble() < FlameLate && late.Count < 2) late.Add(FlameGun);     // the port should have one of them
            flameNext = late.Contains(FlameGun) && random.NextDouble() < FlameNext;
            for (int attempt = 0; attempt < 5000; attempt++)
            {
                if (!Roll()) continue;
                if (ScarceAmmo) CutAmmo();
                Clear(profile);
                AddMelee(profile);
                foreach (Chest chest in chests)
                    foreach (Slot slot in slots[chest])
                    {
                        if (Same(slot.Class, slot.Source.Class) && slot.Count == slot.Source.Count) continue;
                        List<string> ids = slot.Source.Ids;
                        for (int i = 0; i < ids.Count; i++)
                            profile.Loot[ids[i]] = slot.Left > 0 && i >= slot.Left ? new LootChoice(Loot.Nothing, 0) : new LootChoice(slot.Class, slot.Count);
                    }
                if (Throwables) AddKnives(profile);
                if (Healing) AddHealing(profile);
                if (ScarceAmmo) AddBottles(profile);
                return;
            }
            throw new InvalidOperationException("No fair loot could be found. Try again.");
        }

        // Weapons that cost enemies their turns are worth less if it is only one.
        private double Worth(Gun gun)
        {
            if (shortStun && gun.Class == ShockerGun) return ShortShocker;
            if (shortFreeze && gun.Class == NitrogenGun) return ShortNitrogen;
            return gun.Tier;
        }

        private static readonly string[] Bottles = { "cw_vodka.s", "cw_gasoline.s" };
        private const int MoreBottles = 3;      // of each

        // Makes up a little for scarce ammunition: one more bottle in a few small stacks.
        private void AddBottles(Profile profile)
        {
            foreach (string bottle in Bottles)
            {
                var stacks = new List<Slot>();
                foreach (Chest chest in chests)
                    if (!chest.Loose) stacks.AddRange(slots[chest].FindAll(s => Same(s.Class, bottle) && s.Source.Ids.Count < 5));
                Shuffled(stacks);
                for (int i = 0; i < Math.Min(MoreBottles, stacks.Count); i++) profile.MoreLoot[stacks[i].Source.Ids[0]] = 1;
            }
        }

        private void ChoosePrize()
        {
            bool blaster = bag.Exists(g => g.Class == BlasterGun), ion = bag.Exists(g => g.Class == IonGun) && !ionStays;
            bool preferIon = random.NextDouble() < PrizeIsIon, early = random.NextDouble() < PrizeEarly;
            prize = ion && (preferIon || !blaster) ? IonGun : blaster ? BlasterGun : null;
            prizeFrom = early ? 2 : AfterSewers;
            prizeUntil = early ? AfterSewers - 1 : ChapterEnd[1];
        }

        private static readonly string[] SaveAmmo = { "cw_axe.s", "cw_baseball.s" };

        // The axe and the baseball bat save ammunition, so every run has both by the end of the museum. One that had to make
        // room for ammunition or armor, or that was moved further, comes on top in a chest with room for one more stack.
        private void AddMelee(Profile profile)
        {
            foreach (string weapon in SaveAmmo)
            {
                bool there = false;
                foreach (Chest chest in chests)
                    foreach (Slot slot in slots[chest].FindAll(s => Same(s.Class, weapon)))
                        if (chest.Phase <= ChapterEnd[1]) there = true;
                        else { slot.Class = Loot.Nothing; slot.Count = 0; }
                if (there) continue;
                // The first chest with room keeps it for the knives.
                Chest to = Weighted(chests.ToArray(), c => c.Loose || c.CanMiss || c.Phase == 1 || c.Phase > ChapterEnd[1] || c.Stacks >= Chest.MostStacks
                    || profile.ExtraLoot.ContainsKey(Profile.Key(c.Level, c.FileName)) ? 0 : Chapter(c.Phase) == 0 ? 2 : 1);
                if (to != null) profile.ExtraLoot[Profile.Key(to.Level, to.FileName)] = new LootChoice(weapon, 1);
            }
        }

        private const int KnivesUntil = 7;      // phase: the museum with the old ship

        private const int KnifeChests = 4;      // besides the first one

        private void AddKnives(Profile profile)
        {
            int left = KnifeChests;
            foreach (Chest chest in Shuffled(chests.FindAll(c => c.Stacks < Chest.MostStacks && c.Phase <= KnivesUntil
                && !profile.ExtraLoot.ContainsKey(Profile.Key(c.Level, c.FileName)))))
            {
                bool first = chest.Phase == 1;
                if (first || left-- > 0)
                    profile.ExtraLoot[Profile.Key(chest.Level, chest.FileName)] = new LootChoice("cw_knife_throwing.s", first ? 6 : random.Next(4, 7));
            }
        }

        // From the weakest up, with the health each gives back
        private static readonly string[] Cures =
        {
            "ci_painkiller.s", "ci_food.s", "ci_adhesive_tape.s", "ci_bandage.s", "ci_healing_ointment.s", "ci_ultrahealer.s"
        };
        private static readonly int[] CureHealth = { 10, 20, 30, 35, 50, 80 };

        // Every chapter gives about a third more healing: some stacks become the next better kind, others get more items.
        // Comes last, so the rest of a run is the same with and without it.
        private void AddHealing(Profile profile)
        {
            for (int chapter = 0; chapter < ChapterEnd.Length; chapter++)
            {
                var stacks = new List<LootSlot>();
                foreach (Chest chest in chests)
                    if (Chapter(chest.Phase) == chapter) stacks.AddRange(chest.Slots.FindAll(s => Among(Cures, s.Class)));
                var kinds = stacks.ConvertAll(s => Array.FindIndex(Cures, c => Same(c, s.Class)));
                var more = stacks.ConvertAll(s => 0);
                double before = 0, gained = 0;
                for (int i = 0; i < stacks.Count; i++) before += CureHealth[kinds[i]] * stacks[i].Ids.Count;
                double goal = before * (0.25 + 0.15 * random.NextDouble()), most = goal + 0.05 * before;
                for (int tries = 0; tries < 200 && gained < goal; tries++)
                {
                    int i = random.Next(stacks.Count), items = stacks[i].Ids.Count + more[i];
                    bool better = random.Next(2) == 0;
                    bool done = better ? kinds[i] == Cures.Length - 1 || CureHealth[kinds[i]] > CureHealth[Original(stacks[i])]
                        : items >= Chest.MostItems || more[i] == 2;
                    if (done) continue;
                    double gain = better ? (CureHealth[kinds[i] + 1] - CureHealth[kinds[i]]) * items : CureHealth[kinds[i]];
                    if (gained + gain > most) continue;
                    gained += gain;
                    if (better) kinds[i]++;
                    else more[i]++;
                }
                for (int i = 0; i < stacks.Count; i++)
                {
                    if (kinds[i] != Original(stacks[i]))
                        foreach (string id in stacks[i].Ids) profile.Loot[id] = new LootChoice(Cures[kinds[i]], 0);
                    if (more[i] > 0) profile.MoreLoot[stacks[i].Ids[0]] = more[i];
                }
            }
        }

        private static int Original(LootSlot cure) { return Array.FindIndex(Cures, c => Same(c, cure.Class)); }

        // What the main three carry at the start, following changes made on the Allies tab.
        private void ReadStart(GameData data, Profile profile)
        {
            startAmmo = new List<string>();
            startGuns = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            startRounds = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            usualGuns = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            carriers = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            var usualRounds = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            foreach (Ally ally in AllyFeature.Allies(data))
            {
                if (!ally.Starter) continue;
                var kinds = new List<string> { PistolGun };
                foreach (Gun gun in Guns) kinds.Add(gun.Class);
                foreach (string kind in kinds)
                {
                    int have;
                    if (!profile.Items.TryGetValue(Profile.Key(ally.Id, kind), out have)) ally.Items.TryGetValue(kind, out have);
                    if (have > 0) Add(carriers, kind, 1);
                }
                var weapons = new Dictionary<string, string>(OtherAmmo, StringComparer.OrdinalIgnoreCase);
                foreach (Gun gun in Guns) if (gun.Ammo != null) weapons[gun.Class] = gun.Ammo;
                foreach (var weapon in weapons)
                {
                    int count;
                    if (!profile.Items.TryGetValue(Profile.Key(ally.Id, weapon.Key), out count)) ally.Items.TryGetValue(weapon.Key, out count);
                    if (count > 0 && !startAmmo.Contains(weapon.Value)) startAmmo.Add(weapon.Value);
                    Add(startGuns, weapon.Value, count);
                    ally.Items.TryGetValue(weapon.Key, out count);
                    Add(usualGuns, weapon.Value, count);
                }
                foreach (string ammo in Clips.Keys)
                {
                    int count;
                    if (!profile.Items.TryGetValue(Profile.Key(ally.Id, ammo), out count)) ally.Items.TryGetValue(ammo, out count);
                    Add(startRounds, ammo, count);
                    ally.Items.TryGetValue(ammo, out count);
                    Add(usualRounds, ammo, count);
                }
            }
            double usual = 0, now = 0;
            foreach (var bullet in Bullets)     // rounds without a gun do not count
            {
                if (Of(usualGuns, bullet.Key) > 0) usual += Of(usualRounds, bullet.Key) * bullet.Value;
                if (Of(startGuns, bullet.Key) > 0) now += Of(startRounds, bullet.Key) * bullet.Value;
            }
            missingBullets = Math.Max(0, usual - now);
        }

        private static void Add(Dictionary<string, int> counts, string key, int n)
        {
            counts[key] = Of(counts, key) + n;
        }

        private static int Of(Dictionary<string, int> counts, string key)
        {
            int n;
            counts.TryGetValue(key, out n);
            return n;
        }

        private List<Gun> Weapons()
        {
            var result = new List<Gun>();
            foreach (Gun gun in Guns)
            {
                // The launcher from the chests opens the hotel door, so that one always stays.
                if (!FixedPlaces && (gun.Class == ShotgunGun || gun.Class == IonGun || gun.Class == DeviceGun)) continue;
                int copies = gun.Needed ? gun.Copies : gun.Copies - Of(carriers, gun.Class);
                for (int i = 0; i < copies; i++) result.Add(gun);
            }
            // The original launcher's chest needs one of these.
            if (!result.Exists(g => Among(Heavy, g.Class))) result.Add(Array.Find(Guns, g => Same(g.Class, Heavy[0])));
            AddSidearm(result, PistolGun, Pistol, 2.5);
            AddSidearm(result, RifleGun, Rifle, 5);
            return result;
        }

        // One for each of the main three who starts without.
        private void AddSidearm(List<Gun> result, string cls, string ammo, double tier)
        {
            var gun = new Gun { Class = cls, Ammo = ammo, Tier = tier, Until = SidearmsUntil, Hurry = 0.15, Sure = true };
            for (int i = Of(carriers, cls); i < 3; i++) result.Add(gun);
        }

        private static bool Same(string a, string b)
        {
            return string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
        }

        private static bool Among(string[] list, string cls)
        {
            return Array.Exists(list, x => Same(x, cls));
        }

        private Kind KindOf(LootSlot slot)
        {
            if (slot.Ids.Exists(Locked.Contains)) return Kind.Other;
            if (Armor && Among(Vests, slot.Class)) return Kind.Armor;
            if (Array.Exists(Guns, g => Same(g.Class, slot.Class))) return Kind.Gun;
            if (Clips.ContainsKey(slot.Class)) return Kind.Ammo;
            if (Among(Melee, slot.Class)) return Kind.Melee;
            if (Among(Super, slot.Class)) return Kind.Super;
            return Array.Exists(Thrown, t => Same(t.Class, slot.Class)) ? Kind.Throwable : Kind.Other;
        }

        // The usefulness a chest's weapon should have.
        private static double Target(Chest chest)
        {
            if (IsTreasure(chest)) return 6.5;      // its other contents make up for a plainer weapon
            return Math.Min(Chapter(chest.Phase) == ChapterEnd.Length - 1 ? 4 : 8, chest.Rating);     // too late for the good ones
        }

        // The safe and the blocked tunnel in the port, which take some effort to open
        private static bool IsTreasure(Chest chest)
        {
            return chest.CanMiss && !chest.Loose && chest.Rating >= 8;
        }

        private bool Roll()
        {
            slots = new Dictionary<Chest, List<Slot>>();
            foreach (Chest chest in chests)
                slots[chest] = chest.Slots.ConvertAll(s => new Slot { Source = s, Kind = KindOf(s), Class = s.Class, Count = s.Count });
            MoveWeapons();
            if (Armor && !RollArmor()) return false;
            if (!MakeRoom()) return false;
            if (flameNext && !MoveRoom()) return false;
            LateSuper();
            HideSuperInTrunk();
            HideSuper();
            if (!DealWeapons()) return false;
            var guns = new Dictionary<string, int>(startGuns, StringComparer.OrdinalIgnoreCase);    // owned from earlier phases

            // Ammunition usable from earlier phases, with the last phase that supplied it.
            var last = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            foreach (string ammo in startAmmo) last[ammo] = 0;
            // Kinds whose weapon might have been missed: less ammunition is spent on those.
            var doubtful = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var supplied = new HashSet<string>(StringComparer.OrdinalIgnoreCase);    // "<ammo>|<chapter>"

            for (int phase = 1; phase < Chest.Phases.Length; phase++)
            {
                foreach (string ammo in last.Keys) if (phase - last[ammo] > LongestWait) return false;

                var found = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);  // new this phase, and whether it may be missed
                var inPhase = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
                if (!FixedPlaces && phase == ShotgunPhase && !last.ContainsKey(Shells)) found[OtherAmmo["cw_shotgun.s"]] = false;

                // Chests of one phase are opened in any order, so bullets for a gun may lie in another chest than the gun.
                var near = new List<string>();
                foreach (Chest chest in chests.FindAll(c => c.Phase == phase && !c.CanMiss))
                    foreach (Slot slot in slots[chest])
                        if (slot.Kind == Kind.Gun && dealt[slot].Ammo != null && Bullets.ContainsKey(dealt[slot].Ammo)) near.Add(dealt[slot].Ammo);

                foreach (Chest chest in Shuffled(chests.FindAll(c => c.Phase == phase)))
                {
                    List<Slot> here = slots[chest];
                    var ammoSlots = Shuffled(here.FindAll(s => s.Kind == Kind.Ammo));
                    var own = new List<string>(near);

                    foreach (Slot slot in here.FindAll(s => s.Kind == Kind.Gun))
                    {
                        // Without an ammunition stack, a spare melee weapon makes room for one.
                        Slot forAmmo = ammoSlots.Count > 0 ? ammoSlots[0] : Random(here.FindAll(s => s.Kind == Kind.Melee));
                        Gun gun = dealt[slot];
                        slot.Class = gun.Class;
                        slot.Count = 0;
                        if (chest.Boards || chest.Trunk)
                        {
                            if (gun.Ammo != null) found[gun.Ammo] = false;      // the rockets for it come from the city
                            continue;
                        }
                        if (gun.Class == DeviceGun) continue;       // not a gun, so ammunition may lie next to it
                        if (gun.Ammo == null)
                        {
                            // Ammunition for something else would look odd with it. Other chests make up for the bullets.
                            if (here.Exists(s => s.Kind == Kind.Gun && dealt[s].Ammo != null)) continue;
                            foreach (Slot spare in ammoSlots)
                            {
                                spare.Kind = Kind.Other;
                                spare.Class = Loot.Nothing;
                                spare.Count = 0;
                            }
                            ammoSlots.Clear();
                            continue;
                        }

                        ammoSlots.Remove(forAmmo);
                        forAmmo.Kind = Kind.Ammo;
                        Fill(forAmmo, gun.Ammo, Bullets.ContainsKey(gun.Ammo) ? 2 : 1);
                        own.Add(gun.Ammo);
                        bool missable;
                        found[gun.Ammo] = chest.CanMiss && (!found.TryGetValue(gun.Ammo, out missable) || missable);
                        supplied.Add(gun.Ammo + "|" + Chapter(phase));
                    }

                    // The locked rockets
                    foreach (Slot slot in here.FindAll(s => s.Kind == Kind.Other))
                        if (Clips.ContainsKey(slot.Class))
                        {
                            found[slot.Class] = false;
                            supplied.Add(slot.Class + "|" + Chapter(phase));
                        }

                    foreach (Slot slot in ammoSlots)
                    {
                        string ammo = PickAmmo(phase, last, doubtful, own, inPhase, supplied, guns);
                        // Nobody can use any yet: some for the gun in the plank scene, which is certain to come next.
                        if (ammo == null && phase <= ShotgunPhase) ammo = SceneAmmo();
                        if (ammo == null) return false;
                        Fill(slot, ammo, 1);
                        int times;
                        inPhase.TryGetValue(ammo, out times);
                        inPhase[ammo] = times + 1;
                        supplied.Add(ammo + "|" + Chapter(phase));
                    }
                }

                foreach (Chest chest in chests.FindAll(c => c.Phase == phase))
                    foreach (Slot slot in slots[chest])
                        if (slot.Kind == Kind.Gun && dealt[slot].Ammo != null) Add(guns, dealt[slot].Ammo, 1);
                foreach (string ammo in inPhase.Keys) last[ammo] = phase;
                foreach (var f in found)
                {
                    if (!f.Value) doubtful.Remove(f.Key);
                    else if (!last.ContainsKey(f.Key)) doubtful.Add(f.Key);
                    last[f.Key] = phase;
                }

                // Every weapon owned by the end of a chapter was supplied in it.
                if (Array.IndexOf(ChapterEnd, phase) >= 0)
                    foreach (string ammo in last.Keys)
                        if (!supplied.Contains(ammo + "|" + Chapter(phase))
                            && (FixedPlaces || phase != ChapterEnd[0] || !Same(ammo, OtherAmmo["cw_shotgun.s"]))) return false;
            }

            if (!EnoughBullets() || !EnoughScarce()) return false;
            if (!BalanceBullets()) return false;
            RollOthers();
            return true;
        }

        // From the weakest up, and the value of the chest each suits
        private static readonly string[] Vests = { "ci_vest.s", "ci_bullet_proof_vest.s", "ci_kevlar_vest.s" };
        private static readonly double[] VestTier = { 2.5, 5, 7 };
        private const double EarlyKevlar = 0.35;    // chance that the port may have one

        private bool RollArmor()
        {
            var places = new List<KeyValuePair<Chest, Slot>>();
            foreach (Chest chest in chests)
                foreach (Slot slot in slots[chest])
                    if (slot.Kind == Kind.Armor) places.Add(new KeyValuePair<Chest, Slot>(chest, slot));
            List<int> kinds = Shuffled(places.ConvertAll(p => Array.FindIndex(Vests, v => Same(v, p.Value.Class))));

            for (int i = 0; i < places.Count; i++)
            {
                Chest from = places[i].Key;
                bool late = Chapter(from.Phase) == ChapterEnd.Length - 1;
                if (random.NextDouble() >= (late ? 0.75 : 0.5)) continue;
                // The laboratory gets none in return, and better chests are preferred.
                Chest to = Weighted(chests.ToArray(), c => c.Loose || c.Rating < 4 || Chapter(c.Phase) == ChapterEnd.Length - 1
                    || slots[c].Exists(s => s.Kind == Kind.Armor) || Spare(c).Count == 0
                    ? 0 : Math.Exp(0.3 * Math.Min(8, c.Rating)) * (c.Phase < from.Phase ? 1 : 0.25));
                if (to == null) continue;
                Slot place = Random(Spare(to)), old = places[i].Value;
                old.Kind = place.Kind;
                old.Class = place.Class;
                old.Count = place.Count;
                place.Kind = Kind.Armor;
                places[i] = new KeyValuePair<Chest, Slot>(to, place);
            }

            // Enough for the main three in time, and not all at once
            int port = places.FindAll(p => Chapter(p.Key.Phase) == 0).Count, soon = places.FindAll(p => Chapter(p.Key.Phase) <= 1 && !p.Key.CanMiss).Count;
            if (port < 2 || port > 4 || soon < 3 || !places.Exists(p => Chapter(p.Key.Phase) == 0 && !p.Key.CanMiss)) return false;

            bool early = random.NextDouble() < EarlyKevlar;
            double cost = ArmorCost(places, kinds, early);
            for (int step = 0; step < 200; step++)
            {
                int a = random.Next(kinds.Count), b = random.Next(kinds.Count), kind = kinds[a];
                if (kind == kinds[b]) continue;
                kinds[a] = kinds[b]; kinds[b] = kind;
                double now = ArmorCost(places, kinds, early);
                if (now <= cost || random.NextDouble() < Math.Exp(cost - now)) cost = now;
                else { kinds[b] = kinds[a]; kinds[a] = kind; }
            }
            if (cost >= Impossible) return false;
            for (int i = 0; i < places.Count; i++)
            {
                places[i].Value.Class = Vests[kinds[i]];
                places[i].Value.Count = 0;
            }
            return true;
        }

        // Single items in a chest that may make room for armor. If that takes the only ammunition, DealWeapons puts a
        // weapon there that needs none.
        private List<Slot> Spare(Chest chest)
        {
            return slots[chest].FindAll(s => s.Source.Ids.Count == 1
                && (s.Kind == Kind.Ammo || s.Kind == Kind.Melee || (Throwables && s.Kind == Kind.Throwable)));
        }

        private static double ArmorCost(List<KeyValuePair<Chest, Slot>> places, List<int> kinds, bool early)
        {
            double cost = 0;
            int inPort = 0, best = Vests.Length - 1;
            for (int i = 0; i < places.Count; i++)
            {
                Chest chest = places[i].Key;
                double off = VestTier[kinds[i]] - Math.Min(8, chest.Rating);
                cost += off * off / 6;
                if (kinds[i] == 0 && chest.Phase > ChapterEnd[1]) cost += 4;        // no use by then
                if (kinds[i] != best) continue;
                if (Chapter(chest.Phase) == 0 && (!early || ++inPort > 1)) cost += Impossible;
                if (chest.Phase <= ChapterEnd[1] && chest.Rating < 4) cost += Impossible;       // a worthy find
            }
            return cost;
        }

        private const double BulletsKept = 0.88;    // of the firepower the run was rolled with
        private const double ShellShare = 1.1;      // of the original shells, in the whole game; more against tougher enemies
        private const double MostShellGrowth = 1.5; // of a stack, if the shotgun comes late and there are few

        // Settles how many bullets each stack has. The shells of the whole run come close to the wanted number, with more if
        // more of the main three start with a shotgun. The other kinds give the rest of what each chapter should have.
        // Ovitz keeps all in the plank scene, where he fights alone.
        private bool BalanceBullets()
        {
            double[] original = new double[ChapterEnd.Length], rifles = new double[ChapterEnd.Length];     // firepower
            double wanted = 0, have = 0, scene = 0;
            foreach (Chest chest in chests)
                foreach (Slot slot in slots[chest])
                {
                    int items = slot.Source.Ids.Count;
                    double power = Firepower(slot.Source.Class, slot.Source.Count, items);
                    original[Chapter(chest.Phase)] += power;
                    if (Same(slot.Source.Class, Rifle)) rifles[Chapter(chest.Phase)] += power;
                    if (Same(slot.Source.Class, Shells)) wanted += Rounds(Shells, slot.Source.Count) * items;
                    if (!Same(slot.Class, Shells)) continue;
                    if (chest.Scene) scene += Rounds(Shells, slot.Count) * items;
                    else have += Rounds(Shells, slot.Count) * items;
                }
            double usual = 0, now = 0;
            for (int i = 0; i < original.Length; i++)
            {
                usual += original[i] * BulletShare;
                now += original[i] * Math.Max(BulletShare, health[i]);
            }
            wanted *= ShellShare * Users(Shells, startGuns) * now / usual;
            double shellShare = have == 0 ? 1 : Math.Max(0, Math.Min(MostShellGrowth, (wanted - scene) / have));

            // Its own random numbers, so the rest of a seed's run does not depend on this.
            Random before = random;
            random = new Random((int)have);
            try
            {
                double rest = 0;
                for (int chapter = 0; chapter < ChapterEnd.Length; chapter++)
                {
                    double goal = BulletGoal(chapter, original[chapter]) * BulletsKept;
                    var bullets = new List<Slot>();
                    foreach (Chest chest in chests.FindAll(c => Chapter(c.Phase) == chapter))
                    {
                        List<Slot> here = slots[chest].FindAll(s => Bullets.ContainsKey(s.Class));
                        if (chest.Scene) goal -= Sum(here);
                        else bullets.AddRange(here);
                    }
                    List<Slot> shells = bullets.FindAll(s => Same(s.Class, Shells)), others = bullets.FindAll(s => !Same(s.Class, Shells));
                    Scale(shells, shellShare, 2, ref rest);
                    double left = goal - Sum(shells), room = Math.Max(1, health[chapter] / 1.4);
                    if (Sum(others) > left)
                    {
                        // Rifles are what the main three mostly shoot with, so their rounds are cut last.
                        List<Slot> rifle = others.FindAll(s => Same(s.Class, Rifle));
                        double part = 0, share = Math.Max(LeastKept, left / Sum(others));
                        Scale(rifle, Math.Min(1, Math.Max(share, RifleShare * BulletsKept * rifles[chapter] / Math.Max(1, Sum(rifle)))), 2, ref part);
                        others.RemoveAll(rifle.Contains);
                        share = Math.Min(1, Math.Max(LeastKept, (left - Sum(rifle)) / Math.Max(1, Sum(others))));
                        foreach (string kind in Bullets.Keys)
                        {
                            part = 0;
                            Scale(others.FindAll(s => Same(s.Class, kind)), share, 2, ref part);
                        }
                        // Rounding may take too much from stacks of several items.
                        if (Sum(bullets) < goal * 0.99) Raise(bullets.FindAll(s => !Same(s.Class, Shells)), left, room);
                    }
                    else if (!Raise(others, left, room) && !Raise(bullets, goal, room)) return false;
                }
            }
            finally
            {
                random = before;
            }
            return EnoughEarly(EarlyShare * BulletsKept);
        }

        private const double LeastKept = 0.6;       // of any kind but shells

        // What rounding gives or takes ("rest") is made up for in the next stack.
        private static void Scale(List<Slot> stacks, double share, int least, ref double rest)
        {
            foreach (Slot slot in stacks)
            {
                int items = slot.Source.Ids.Count;
                double rounds = Rounds(slot.Class, slot.Count) * items * share + rest;
                slot.Count = Math.Max(least, (int)Math.Round(rounds / items));
                rest = rounds - slot.Count * items;
            }
        }

        private const double ScarceBullets = 0.75, ScarceHeavy = 0.72;      // of the usual rounds
        private const double ScarceLeast = 0.8;     // of the original firepower in the whole game; below that it gets too hard

        // Takes its share from every stack, at least one round is left. Ovitz keeps all in the plank scene, and the rocket for
        // the hotel door is not touched. Darts are rarer than in the original anyway. Comes last, so the rest of a run is the
        // same with and without it.
        private void CutAmmo()
        {
            double original = 0, all = 0, scene = 0;
            foreach (Chest chest in chests)
                foreach (Slot slot in slots[chest])
                {
                    double power = Firepower(slot.Class, slot.Count, slot.Source.Ids.Count);
                    original += Firepower(slot.Source.Class, slot.Source.Count, slot.Source.Ids.Count);
                    all += power;
                    if (chest.Scene) scene += power;
                }
            double bullets = Math.Min(1, Math.Max(ScarceBullets, (original * ScarceLeast - scene) / (all - scene)));
            var stacks = new List<Slot>();
            for (int phase = 1; phase < Chest.Phases.Length; phase++)
                foreach (Chest chest in chests.FindAll(c => c.Phase == phase && !c.Scene)) stacks.AddRange(slots[chest].FindAll(s => s.Kind == Kind.Ammo));
            foreach (string kind in Clips.Keys)
            {
                double rest = 0;
                if (!Same(kind, "ca_darts.s")) Scale(stacks.FindAll(s => Same(s.Class, kind)), Bullets.ContainsKey(kind) ? bullets : ScarceHeavy, 1, ref rest);
            }
        }

        private string SceneAmmo()
        {
            if (!FixedPlaces) return Shells;
            return dealt[slots[chests.Find(c => c.Scene)].Find(s => s.Kind == Kind.Gun)].Ammo;
        }

        // Places that always hold a gun
        private static bool Stays(Slot slot)
        {
            return IsDoorKey(slot) || slot.Source.Ids.Contains(Chest.SceneGun)
                || slot.Source.Ids.Contains(Chest.BoardsGun) || slot.Source.Ids.Contains(Chest.TrunkGun);
        }

        // Sometimes a 200-damage weapon trades places with the gun behind the boards.
        private void HideSuper()
        {
            Chest boards = chests.Find(c => c.Boards);
            if (boards == null || ionStays || random.NextDouble() >= SuperBehindBoards) return;
            TakeSuper(slots[boards][0]);
        }

        // The same for the car, where such a weapon fits best.
        private void HideSuperInTrunk()
        {
            Chest trunk = chests.Find(c => c.Trunk);
            if (trunk != null && !deviceStays && random.NextDouble() < SuperInTrunk) TakeSuper(slots[trunk][0]);
        }

        // One is still worth finding right before the end, unlike a weapon to use again and again.
        private void LateSuper()
        {
            bool wanted = random.NextDouble() < SuperInLab;
            foreach (Chest chest in chests)
            {
                Slot slot = slots[chest].Find(s => s.Source.Ids.Contains(LabBlaster));
                if (slot != null && slot.Kind == Kind.Gun && wanted) TakeSuper(slot);
            }
        }

        // Puts a 200-damage weapon from the city in a gun's place, and the other way round.
        private void TakeSuper(Slot place)
        {
            Chest from = Random(chests.FindAll(c => !c.Loose && Chapter(c.Phase) == 2
                && slots[c].Exists(s => s.Kind == Kind.Super) && !slots[c].Exists(s => s.Kind == Kind.Gun)));
            if (from == null) return;
            Slot super = slots[from].Find(s => s.Kind == Kind.Super);
            super.Kind = Kind.Gun;
            place.Kind = Kind.Super;
            place.Class = super.Class;
        }

        // Sometimes a weapon trades places with a stack of ammunition in another good chest of the same chapter.
        private void MoveWeapons()
        {
            foreach (Chest from in chests)
            {
                Slot gun = slots[from].Find(s => s.Kind == Kind.Gun);
                if (gun == null || Stays(gun) || gun.Source.Ids.Contains(LabBlaster) || random.NextDouble() > 0.4) continue;
                Chest to = Random(chests.FindAll(c => Chapter(c.Phase) == Chapter(from.Phase) && c.Rating >= 4
                    && !slots[c].Exists(s => s.Kind == Kind.Gun)
                    && slots[c].FindAll(s => s.Kind == Kind.Ammo).Count >= 2));
                if (to == null) continue;
                Slot place = Random(slots[to].FindAll(s => s.Kind == Kind.Ammo && s.Source.Ids.Count == 1));
                if (place == null) continue;
                place.Kind = Kind.Gun;
                gun.Kind = Kind.Ammo;
            }
        }

        // The chests of the sewers and the museum basement have no weapons. One gets a place for the flame thrower, and a plain
        // chest in the port gets ammunition instead.
        private bool MoveRoom()
        {
            Chest from = Weighted(chests.ToArray(), c => Chapter(c.Phase) == 0 && slots[c].Exists(s => s.Kind == Kind.Gun && !Stays(s)) ? Math.Exp(-0.6 * c.Rating) : 0);
            Predicate<Slot> room = s => s.Kind == Kind.Ammo && s.Source.Ids.Count == 1;
            Chest to = Weighted(chests.ToArray(), c => !IsNext(c) || c.CanMiss || slots[c].Exists(s => s.Kind == Kind.Gun) || !slots[c].Exists(room) ? 0
                : 1.0 / slots[c].FindAll(s => s.Kind == Kind.Ammo).Count * (c.Phase == 4 ? 3 : 1));     // one chest in the sewers, two in the basement
            if (from == null || to == null) return false;
            slots[from].Find(s => s.Kind == Kind.Gun && !Stays(s)).Kind = Kind.Ammo;
            Random(slots[to].FindAll(room)).Kind = Kind.Gun;
            return true;
        }

        private static bool IsNext(Chest chest) { return chest.Phase == 4 || chest.Phase == 5; }

        // Turns stacks of ammunition into places for the weapons that come on top of the usual number, in chests
        // that keep or get another stack for the ammunition. If there are fewer weapons than usual, ammunition takes
        // their place, mostly in the poorer chests.
        private bool MakeRoom()
        {
            int places = 0;
            foreach (Chest chest in chests) places += slots[chest].FindAll(s => s.Kind == Kind.Gun).Count;
            for (; places > bag.Count; places--)
            {
                Chest from = Weighted(chests.ToArray(), c => slots[c].Exists(s => s.Kind == Kind.Gun && !Stays(s)) ? Math.Exp(-0.6 * c.Rating) : 0);
                slots[from].Find(s => s.Kind == Kind.Gun && !Stays(s)).Kind = Kind.Ammo;
            }
            for (; places < bag.Count; places++)
            {
                Chest to = Weighted(chests.ToArray(), c =>
                {
                    List<Slot> here = slots[c];
                    bool room = here.FindAll(s => s.Kind == Kind.Ammo).Count >= 2 || (Throwables && here.Exists(s => s.Kind == Kind.Throwable));
                    return c.CanMiss || c.Phase > SidearmsUntil || !room || here.Exists(s => s.Kind == Kind.Gun)
                        || !here.Exists(s => s.Kind == Kind.Ammo && s.Source.Ids.Count == 1) ? 0 : 1;
                });
                if (to == null) return false;
                Random(slots[to].FindAll(s => s.Kind == Kind.Ammo && s.Source.Ids.Count == 1)).Kind = Kind.Gun;
                if (slots[to].Exists(s => s.Kind == Kind.Ammo)) continue;
                List<Slot> thrown = slots[to].FindAll(s => s.Kind == Kind.Throwable);
                thrown.Sort((a, b) => a.Source.Ids.Count.CompareTo(b.Source.Ids.Count));
                thrown[0].Kind = Kind.Ammo;
            }
            return true;
        }

        private sealed class Place { public Chest Chest; public Slot Slot; public bool RoomForAmmo; }

        private static bool IsDoorKey(Slot slot)
        {
            return slot.Source.Ids.Contains(LootFeature.DoorKey);
        }

        // Spreads the weapons over the weapon places: starts at random, then lets pairs trade places, mostly
        // when that brings weapons closer to the value of their chest.
        private bool DealWeapons()
        {
            var places = new List<Place>();
            foreach (Chest chest in chests)
                foreach (Slot slot in slots[chest])
                    if (slot.Kind == Kind.Gun)
                        places.Add(new Place
                        {
                            Chest = chest, Slot = slot,
                            RoomForAmmo = slots[chest].Exists(s => s.Kind == Kind.Ammo || s.Kind == Kind.Melee)
                        });
            var guns = new List<Gun>(bag);
            if (guns.Count != places.Count) throw new InvalidOperationException("Unexpected number of weapons in the chests.");

            Shuffled(guns);
            neededPhase = random.Next(2, FixedPlaces ? 10 : 9);
            double cost = Cost(places, guns);
            for (int step = 0; step < 300; step++)
            {
                int a = random.Next(guns.Count), b = random.Next(guns.Count);
                if (guns[a] == guns[b]) continue;
                Swap(guns, a, b);
                double now = Cost(places, guns);
                if (now <= cost || random.NextDouble() < Math.Exp(cost - now)) cost = now;
                else Swap(guns, a, b);
            }
            if (cost >= Impossible) return false;
            dealt = new Dictionary<Slot, Gun>();
            for (int i = 0; i < places.Count; i++) dealt[places[i].Slot] = guns[i];
            return true;
        }

        private const double Impossible = 1000;

        private double Cost(List<Place> places, List<Gun> guns)
        {
            double cost = 0;
            bool unarmed = !startAmmo.Exists(Bullets.ContainsKey);
            if (Of(carriers, FlameGun) == 0)
            {
                bool early = false, next = false;
                for (int i = 0; i < places.Count; i++)
                {
                    if (guns[i].Class != FlameGun) continue;
                    early |= places[i].Chest.Phase <= FlameUntil;
                    next |= IsNext(places[i].Chest);
                }
                if (!early) cost += 9;
                if (flameNext && !next) cost += 9;
            }
            for (int i = 0; i < places.Count; i++)
            {
                if (unarmed && places[i].Chest.Scene && (guns[i].Ammo == null || !Bullets.ContainsKey(guns[i].Ammo))) cost += Impossible;
                if (places[i].Chest.Scene && (guns[i].Class == ShotgunGun) != shotgunStays) cost += Impossible;
                int phase = places[i].Chest.Phase;
                bool boards = places[i].Chest.Boards;
                if (boards && ((guns[i].Class == IonGun) != ionStays || (guns[i].Ammo != null && !guns[i].Needed) || TooPlain(guns[i]))) cost += Impossible;
                bool device = guns[i].Class == DeviceGun, trunk = places[i].Chest.Trunk;
                if (trunk && (device != deviceStays || (guns[i].Ammo != null && !guns[i].Needed) || (!device && TooPlain(guns[i])))) cost += Impossible;
                if (trunk && (guns[i].Class == BlasterGun || guns[i].Class == IonGun)) cost -= 2;     // or they would hardly ever be there
                if (device && places[i].Chest.Scene) cost += Impossible;      // Ovitz has to fight with it
                if (boards && guns[i].Class == BlasterGun) cost -= 1.5;     // a worthy find
                bool isPrize = guns[i].Class == prize;
                if (isPrize && (phase < prizeFrom || phase > prizeUntil || places[i].Chest.CanMiss)) cost += Impossible;
                if (Chapter(phase) == ChapterEnd.Length - 1 && !FoundBefore(places, guns, i)) cost += Impossible;
                // In the city the launcher is still in time for the hotel door, which opens to another weapon there as well.
                bool wrongTime = !isPrize && (phase < guns[i].From || phase > guns[i].Until);
                bool noRoom = guns[i].Ammo != null && !places[i].RoomForAmmo;
                if (!((boards || trunk) && guns[i].Needed) && (wrongTime || noRoom)) cost += Impossible;
                if (guns[i].Needed) cost += places[i].Chest.CanMiss && !boards && !trunk ? Impossible : 0.7 * Math.Abs(phase - neededPhase);
                if (guns[i].Needed && places[i].Chest.Scene) cost += 1.5;     // or the scene would give it too often
                if (guns[i].Needed && boards) cost += 1.1;                    // likewise
                if (guns[i].Sure && places[i].Chest.CanMiss) cost += Impossible;
                if (IsDoorKey(places[i].Slot) && !Among(Heavy, guns[i].Class)) cost += Impossible;
                double off = Worth(guns[i]) - Target(places[i].Chest);
                if (late.Contains(guns[i].Class))
                {
                    if (Chapter(phase) == 0) cost += 9;
                    if (Chapter(phase) == 1) off = Math.Min(0, off);        // welcome in the museum, although its chests are plain
                }
                if (guns[i].Class == ShotgunGun && IsTreasure(places[i].Chest)) cost -= 0.8;    // a great find there
                cost += off * off / 6 + guns[i].Hurry * phase;
                for (int j = 0; j < i; j++)     // two of a kind should not come soon after each other
                {
                    int other = places[j].Chest.Phase;
                    if (guns[j] == guns[i] && (guns[i].Sure ? Math.Abs(other - phase) < 2 : Chapter(other) == Chapter(phase))) cost += 1.5;
                }
            }
            return cost;
        }

        // Not good enough for the boards and the trunk. The shocker never is.
        private bool TooPlain(Gun gun)
        {
            return Worth(gun) < 6 || gun.Class == ShockerGun;
        }

        // The laboratory is too late for the first of a kind: another must come earlier, where it is not easy to miss.
        private bool FoundBefore(List<Place> places, List<Gun> guns, int late)
        {
            if (Of(carriers, guns[late].Class) > 0) return true;
            for (int i = 0; i < places.Count; i++)
                if (guns[i] == guns[late] && Chapter(places[i].Chest.Phase) < ChapterEnd.Length - 1 && !places[i].Chest.CanMiss) return true;
            return false;
        }

        private static void Swap(List<Gun> guns, int a, int b)
        {
            Gun g = guns[a]; guns[a] = guns[b]; guns[b] = g;
        }

        private string PickAmmo(int phase, Dictionary<string, int> last, HashSet<string> doubtful, List<string> own,
            Dictionary<string, int> inPhase, HashSet<string> supplied, Dictionary<string, int> guns)
        {
            var choices = new List<string>(last.Keys);
            foreach (string ammo in own) if (!choices.Contains(ammo)) choices.Add(ammo);
            return Weighted(choices.ToArray(), ammo =>
            {
                if (!Bullets.ContainsKey(ammo) && supplied.Contains(ammo + "|" + Chapter(phase))) return 0;
                int since, already;
                double wait = last.TryGetValue(ammo, out since) ? phase - since : 0.5;
                inPhase.TryGetValue(ammo, out already);
                return Demand[ammo] * Users(ammo, guns) * (1 + wait * wait) / ((1 + 3 * already) * (doubtful.Contains(ammo) ? 2 : 1));
            });
        }

        // How many can use this ammunition, compared with the original game: 1 = as many. Only what the main three
        // start with counts, besides pistols and rifles found later that make up for missing ones.
        private double Users(string ammo, Dictionary<string, int> guns)
        {
            if (!Bullets.ContainsKey(ammo)) return 1;
            int usual = Of(usualGuns, ammo), now = Math.Min(3, Of(startGuns, ammo));   // one each at most
            if (now < usual) now = Math.Min(usual, Of(guns, ammo));
            return (1.0 + now) / (1 + usual);
        }

        // As much as the slot had: the same firepower between bullets, otherwise as many clips. Within sensible limits.
        private static void Fill(Slot slot, string ammo, int atLeastClips)
        {
            LootSlot source = slot.Source;
            int items = source.Ids.Count;
            double clips = Clips.ContainsKey(source.Class) ? Rounds(source.Class, source.Count) * items / (double)Clips[source.Class] : 2;
            if (Same(ammo, source.Class) && clips >= atLeastClips)
            {
                slot.Class = source.Class;
                slot.Count = source.Count;
                return;
            }
            double rounds = clips * Clips[ammo];
            if (Bullets.ContainsKey(ammo) && Bullets.ContainsKey(source.Class))
                rounds = clips * Clips[source.Class] * Bullets[source.Class] / Bullets[ammo];
            rounds = Math.Min(Most[ammo], Math.Max(atLeastClips * Clips[ammo], rounds));
            slot.Class = ammo;
            slot.Count = Math.Max(1, (int)Math.Round(rounds / items));
        }

        private static int Rounds(string ammo, int count)
        {
            return count == 0 ? Clips[ammo] : count;
        }

        private static double Firepower(string cls, int count, int items)
        {
            return Bullets.ContainsKey(cls) ? Rounds(cls, count) * items * Bullets[cls] : 0;
        }

        // Adds rounds to the bullet stacks of each chapter until there are enough.
        private bool EnoughBullets()
        {
            // Without the usual bullets in their bags, the main three get some at once.
            if (missingBullets > 0 && startAmmo.Exists(Bullets.ContainsKey))
            {
                var first = new List<Slot>();
                foreach (Chest chest in chests)
                    if (chest.Phase == 1) first.AddRange(slots[chest].FindAll(s => Bullets.ContainsKey(s.Class) && startAmmo.Contains(s.Class)));
                if (!Raise(first, missingBullets / 4)) return false;
            }

            int rifles = Of(startGuns, Rifle), usualRifles = Math.Max(1, Of(usualGuns, Rifle));    // owned before the chapter
            for (int chapter = 0; chapter < ChapterEnd.Length; chapter++)
            {
                var bullets = new List<Slot>();
                double rifle = 0, all = 0, share = RifleShare * Math.Min(1, rifles / (double)usualRifles);
                foreach (Chest chest in chests)
                {
                    if (Chapter(chest.Phase) != chapter) continue;
                    foreach (Slot slot in slots[chest])
                    {
                        double original = Firepower(slot.Source.Class, slot.Source.Count, slot.Source.Ids.Count);
                        all += original;
                        if (Same(slot.Source.Class, Rifle)) rifle += original;
                        if (Bullets.ContainsKey(slot.Class)) bullets.Add(slot);
                        if (slot.Kind == Kind.Gun && Same(dealt[slot].Ammo, Rifle)) rifles++;
                    }
                }
                if (!Raise(bullets.FindAll(s => Same(s.Class, Rifle)), rifle * share)) return false;
                if (!Raise(bullets, BulletGoal(chapter, all), Math.Max(1, health[chapter] / 1.4))) return false;
            }

            return EnoughEarly(EarlyShare);
        }

        // The firepower a chapter should have
        private double BulletGoal(int chapter, double original)
        {
            return original * Math.Max(BulletShare, health[chapter]) + (chapter == 0 ? missingBullets : 0);
        }

        private bool EnoughEarly(double share)
        {
            double before = 0, after = 0;
            for (int phase = 1; phase < Chest.Phases.Length; phase++)
            {
                foreach (Chest chest in chests.FindAll(c => c.Phase == phase))
                    foreach (Slot slot in slots[chest])
                    {
                        before += Firepower(slot.Source.Class, slot.Source.Count, slot.Source.Ids.Count);
                        after += Firepower(slot.Class, slot.Count, slot.Source.Ids.Count);
                    }
                if (after < share * before) return false;
            }
            return true;
        }

        // Tops up napalm, rockets and darts to what suits the time their weapon is found.
        private bool EnoughScarce()
        {
            foreach (var kind in Scarce)
            {
                int first = startAmmo.Contains(kind.Key) ? 0 : 99, have = startAmmo.Contains(kind.Key) ? Of(startRounds, kind.Key) : 0;
                var stacks = new List<Slot>();
                foreach (Chest chest in chests)
                    foreach (Slot slot in slots[chest])
                    {
                        if (slot.Kind == Kind.Gun && Same(dealt[slot].Ammo, kind.Key)) first = Math.Min(first, chest.Phase);
                        if (!Same(slot.Class, kind.Key)) continue;
                        have += Rounds(slot.Class, slot.Count) * slot.Source.Ids.Count;
                        if (slot.Kind == Kind.Ammo) stacks.Add(slot);
                    }
                int end = Chest.Phases.Length;
                double goal = kind.Value * Math.Max(0, end - first) / (double)(end - 1);
                while (have < goal)
                {
                    Slot slot = Random(stacks.FindAll(s => Rounds(s.Class, s.Count) * s.Source.Ids.Count < Most[s.Class] * 3 / 2));
                    if (slot == null) return false;
                    slot.Count = Rounds(slot.Class, slot.Count) + 1;
                    have += slot.Source.Ids.Count;
                }
            }
            return true;
        }

        // The usual limit for one stack may be exceeded "room" times, where the battles need far more than usual.
        private bool Raise(List<Slot> stacks, double goal, double room = 1)
        {
            double have = Sum(stacks);
            while (have < goal)
            {
                Slot slot = Random(stacks.FindAll(s => Rounds(s.Class, s.Count) * s.Source.Ids.Count < Most[s.Class] * 1.5 * room));
                if (slot == null) return false;
                int more = Math.Max(1, Clips[slot.Class] / 2 / slot.Source.Ids.Count);
                slot.Count = Rounds(slot.Class, slot.Count) + more;
                have += Firepower(slot.Class, more, slot.Source.Ids.Count);
            }
            return true;
        }

        private static double Sum(List<Slot> stacks)
        {
            double sum = 0;
            foreach (Slot s in stacks) sum += Firepower(s.Class, s.Count, s.Source.Ids.Count);
            return sum;
        }

        private const double BigStackKnives = 2.2, SmallerStack = 0.6;     // chances, compared with a kind that fits as it is

        private void RollOthers()
        {
            Exchange(Kind.Melee);
            if (!Throwables) return;
            Exchange(Kind.Super);
            var places = new List<KeyValuePair<Chest, Slot>>();
            foreach (Chest chest in chests)
                foreach (Slot slot in slots[chest])
                    if (slot.Kind == Kind.Throwable) places.Add(new KeyValuePair<Chest, Slot>(chest, slot));
            Shuffled(places);
            var given = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            foreach (var place in places) place.Value.Class = "";
            foreach (var place in places)
            {
                Chest chest = place.Key;
                Slot slot = place.Value;
                int items = slot.Source.Ids.Count;
                bool rich = slots[chest].Exists(s => s.Kind == Kind.Super || (s.Kind == Kind.Gun && Worth(dealt[s]) > chest.Rating + 2));
                // Good ones make up for a plainer weapon.
                bool treat = IsTreasure(chest) && !slots[chest].Exists(s => s.Kind == Kind.Gun && Worth(dealt[s]) >= 7);
                Func<Throwable, int> most = t => Same(t.Class, slot.Source.Class) ? items : Math.Min(items, t.Most + (treat && t.Strong && t.From <= 3 ? 1 : 0));
                Throwable chosen = Weighted(Thrown, t =>
                {
                    bool special = treat && t.Strong && t.From <= 3;
                    if ((chest.Phase < t.From && !special) || chest.Phase > t.Until) return 0;
                    if (slots[chest].Exists(s => Same(s.Class, t.Class))) return 0;     // no two stacks of the same
                    // Rarer once there are many, so that no run has far more than usual. Knives take the big stacks.
                    return t.Usual * Math.Exp(-2 * Of(given, t.Class) / t.Usual) * (special ? 4 : t.Strong && rich ? 0.2 : 1) * (t.Most == 8 && items > 4 ? BigStackKnives : 1)
                        * (most(t) < items ? SmallerStack : 1);
                });
                slot.Class = chosen.Class;
                slot.Left = most(chosen) < items ? most(chosen) : 0;
                Add(given, slot.Class, most(chosen));
            }
        }

        // The same items as before, in each other's places.
        private void Exchange(Kind kind)
        {
            var places = new List<Slot>();
            foreach (Chest chest in chests) places.AddRange(slots[chest].FindAll(s => s.Kind == kind));
            List<string> items = Shuffled(places.ConvertAll(s => s.Class));
            for (int i = 0; i < places.Count; i++) places[i].Class = items[i];
        }

        private T Weighted<T>(T[] choices, Func<T, double> weight) where T : class
        {
            double[] weights = Array.ConvertAll(choices, c => weight(c));
            double total = 0;
            foreach (double w in weights) total += w;
            double at = random.NextDouble() * total;
            T result = null;
            for (int i = 0; i < choices.Length; i++)
            {
                if (weights[i] <= 0) continue;
                result = choices[i];
                at -= weights[i];
                if (at <= 0) break;
            }
            return result;
        }

        private T Random<T>(List<T> list) where T : class
        {
            return list.Count == 0 ? null : list[random.Next(list.Count)];
        }

        private List<T> Shuffled<T>(List<T> list)
        {
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = random.Next(i + 1);
                T swap = list[i]; list[i] = list[j]; list[j] = swap;
            }
            return list;
        }
    }
}
