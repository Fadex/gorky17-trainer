using System;
using System.Collections.Generic;

namespace Gorky17Trainer
{
    // Shuffles the immunities and armor of monsters. The result is stored as ordinary per-enemy settings,
    // so it can be saved in a profile and edited by hand.
    //
    // - Distraction has its own chance, whatever the monster had originally.
    //   Human soldiers are always immune to distraction (unless that chance is 0).
    //   The toughest monsters keep what they had against distraction, stun and freezing.
    // - The other original immunities, stun included, may be lost; new ones are handed out evenly over the bestiary, so no
    //   weapon becomes useless or a safe answer to everything. Tougher monsters tend to get more.
    // - No other type is stopped by more than about a third of the monsters.
    // - Armor moves by one class at most, in both directions about equally. The toughest monsters never lose any.
    // - A monster never ends up (through this) immune to more than three of these types, or to
    //   distraction, stun and freezing together. Bullets, blades and explosives have no immunity at all.
    internal sealed class ImmunityRandomizer
    {
        public int DistractionChance = 66;
        public int LoseChance = 33;     // for each original immunity except distraction
        public int Extra = 1;           // average number of extra immunities

        public int ArmorChance = 25;    // for each monster to get a different armor class

        private const int MaxTypes = 3;
        private const double MaxShare = 0.35;
        private const double Tough = 0.85;      // the rest of the ranking by health keeps its original control immunities
        private static readonly string[] Types = { "prFire", "prEnergy", "prFreeze", "prGas", "prElect", "prTranq" };
        // Few player weapons are electric or stun, so those matter least.
        private static readonly double[] Weights = { 3, 2, 2, 2, 1, 1 };

        private const int Light = 0, Medium = 1, Heavy = 2;

        // Back to the original immunities and armor
        public static void Clear(Profile profile)
        {
            ClearImmunities(profile);
            ClearArmor(profile);
        }

        private static void ClearImmunities(Profile profile)
        {
            foreach (Immunities monster in Immunities.Table)
                foreach (string key in Immunities.Keys) profile.Values.Remove(Profile.Key(monster.File, key));
        }

        private static void ClearArmor(Profile profile)
        {
            foreach (Immunities monster in Immunities.Table) profile.Values.Remove(Profile.Key(monster.File, "armor"));
        }

        private void RollArmor(Entity enemy, bool tough, Profile profile, Random random)
        {
            int armor = enemy.Values["armor"];
            if (random.Next(100) >= ArmorChance) return;
            int wanted = armor == Light || (armor == Medium && random.Next(2) == 0) ? armor + 1 : armor - 1;
            if (armor > Heavy || (tough && wanted < armor)) return;
            profile.Values[Profile.Key(enemy.File, "armor")] = wanted;
        }

        public void Run(GameData data, Profile profile, Random random)
        {
            ClearImmunities(profile);
            if (ArmorChance > 0) ClearArmor(profile);     // otherwise armor set by hand stays

            // Monsters sharing their record with an ally are left alone, or the ally would change too.
            List<Entity> monsters = EnemyFeature.Enemies(data).FindAll(e =>
            {
                Immunities m = Immunities.Find(e.File);
                return m != null && !m.HasAlly;
            });
            monsters.Sort((a, b) =>
            {
                int byHealth = a.Values["max_hp"].CompareTo(b.Values["max_hp"]);
                return byHealth != 0 ? byHealth : string.CompareOrdinal(a.File, b.File);
            });
            var toughness = new Dictionary<Entity, double>();
            for (int i = 0; i < monsters.Count; i++) toughness[monsters[i]] = i / (double)Math.Max(1, monsters.Count - 1);

            // Random order, so the even spread does not favour the same monsters every time.
            for (int i = monsters.Count - 1; i > 0; i--)
            {
                int j = random.Next(i + 1);
                Entity swap = monsters[i]; monsters[i] = monsters[j]; monsters[j] = swap;
            }

            // What stays of the original
            int most = (int)Math.Ceiling(monsters.Count * MaxShare);
            var used = new int[Types.Length];
            var kept = new Dictionary<Entity, HashSet<string>>();
            foreach (Entity m in monsters)
            {
                var immune = kept[m] = new HashSet<string>();
                if (m.Values["prFlam"] != 0 && random.Next(100) >= LoseChance) immune.Add("prFlam");
                bool tough = toughness[m] >= Tough;
                foreach (string key in new[] { "prDist", "prTranq", "prFreeze" })
                    if (tough && m.Values[key] != 0) immune.Add(key);
                for (int t = 0; t < used.Length; t++)
                {
                    string key = Types[t];
                    if (!immune.Contains(key) && (m.Values[key] == 0 || used[t] >= most || random.Next(100) < LoseChance)) continue;
                    immune.Add(key);
                    used[t]++;
                }
            }

            foreach (Entity m in monsters)
            {
                HashSet<string> immune = kept[m];
                int distraction = DistractionChance > 0 && Immunities.Find(m.File).Human ? 100 : DistractionChance;
                if (random.Next(100) < distraction && !(immune.Contains("prTranq") && immune.Contains("prFreeze"))) immune.Add("prDist");

                int extra = Extra == 0 ? 0 : (int)Math.Round(Extra + (toughness[m] - 0.5) + (random.NextDouble() - 0.5));
                for (int n = 0; n < extra; n++)
                {
                    int t = Pick(immune, used, most, random);
                    if (t < 0) break;
                    immune.Add(Types[t]);
                    used[t]++;
                    if (Types[t] == "prFire" && random.Next(2) == 0) immune.Add("prFlam");
                }

                foreach (string key in Immunities.Keys)
                {
                    int wanted = immune.Contains(key) ? 1 : 0;
                    if (m.Values[key] != wanted) profile.Values[Profile.Key(m.File, key)] = wanted;
                }
            }

            foreach (Entity m in monsters) RollArmor(m, toughness[m] >= Tough, profile, random);
        }

        // The less common a type is so far, the likelier it is picked. -1 if the monster may not get more.
        private static int Pick(HashSet<string> immune, int[] used, int most, Random random)
        {
            if (Array.FindAll(Types, immune.Contains).Length >= MaxTypes) return -1;
            var chance = new double[used.Length];
            double total = 0;
            for (int t = 0; t < used.Length; t++)
            {
                if (immune.Contains(Types[t]) || used[t] >= most) continue;
                if (Types[t] == "prFreeze" && immune.Contains("prDist") && immune.Contains("prTranq")) continue;
                if (Types[t] == "prTranq" && immune.Contains("prDist") && immune.Contains("prFreeze")) continue;
                chance[t] = Weights[t] / ((1 + used[t]) * (1 + used[t]));
                total += chance[t];
            }
            if (total == 0) return -1;
            double at = random.NextDouble() * total;
            for (int t = 0; t < used.Length; t++)
            {
                if (chance[t] == 0) continue;
                at -= chance[t];
                if (at <= 0) return t;
            }
            return -1;
        }
    }
}
