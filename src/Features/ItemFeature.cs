using System;
using System.Collections.Generic;

namespace Gorky17Trainer
{
    // Armor to wear and healing items. All of this was checked in gorky17.exe:
    // - Armor takes its "armor" off every hit, unless the wearer's own armor is better. Its immunity flags count as well.
    // - A healing item gives back "hp". The antidotes only cure, whatever their number, but with 0 the game skips the
    //   whole effect. The gas antidotes have 0, so they do nothing in the original.
    internal sealed class ItemFeature : IFeature
    {
        public const string Cures = "cures";    // not in the scripts: whether an antidote has any effect

        public const string GasAntidotes = "ci_gas_antidotes.s";

        private static readonly string[] Antidotes = { GasAntidotes, "ci_tranqualizing_antidotes.s" };

        private const int Healing = 20, Worn = 30;     // "type" in the scripts

        // What opens the way, by the number of its name, roughly in the order of the game. Nothing about them can be changed.
        private static readonly object[][] KeyNames =
        {
            new object[] { 77, "Transmitter" }, new object[] { 58, "Board" }, new object[] { 74, "Diary" }, new object[] { 59, "Gloves" },
            new object[] { 60, "Note 1" }, new object[] { 61, "Note 2" }, new object[] { 62, "Note 3" }, new object[] { 63, "Oxygen cylinder" },
            new object[] { 64, "Hand" }, new object[] { 30, "Matrix disk" }, new object[] { 1011, "Yellow passkey" }, new object[] { 1012, "Orange passkey" },
            new object[] { 1013, "Red passkey" }, new object[] { 1053, "Key" }, new object[] { 1081, "Special rocket" }
        };

        public static List<Entity> KeyItems(GameData data)
        {
            var result = new List<Entity>();
            foreach (object[] key in KeyNames)
            {
                ScriptFile script = data.Files.Find(f => (f.Is(".itm") || f.FileName.Equals("ci_key.s", StringComparison.OrdinalIgnoreCase))
                    && ScriptText.Get(f.Original, "nameID") == (int)key[0]);
                if (script != null) result.Add(new Entity(script, (string)key[1]));
            }
            return result;
        }

        public static List<Entity> Armor(GameData data)
        {
            var keys = new List<string>(EnemyFeature.Resistances) { "armor" };
            List<Entity> result = Items(data, Worn, keys.ToArray());
            result.Sort((a, b) => a.Values["armor"].CompareTo(b.Values["armor"]));
            return result;
        }

        public static List<Entity> Cure(GameData data)
        {
            List<Entity> result = Items(data, Healing, "hp");
            foreach (Entity item in result)
            {
                if (!IsAntidote(item.File)) continue;
                item.Values[Cures] = item.Values["hp"] > 0 ? 1 : 0;
                item.Values.Remove("hp");
            }
            result.Sort((a, b) => Order(a) != Order(b) ? Order(a).CompareTo(Order(b)) : string.CompareOrdinal(a.Name, b.Name));
            return result;
        }

        private static int Order(Entity item)
        {
            int health;
            return item.Values.TryGetValue("hp", out health) ? health : int.MaxValue;
        }

        public static bool IsAntidote(string file)
        {
            return Array.Exists(Antidotes, a => a.Equals(file, StringComparison.OrdinalIgnoreCase));
        }

        private static List<Entity> Items(GameData data, int type, params string[] keys)
        {
            var result = new List<Entity>();
            HashSet<string> obtainable = Loot.Obtainable(data);
            foreach (ScriptFile f in data.Files)
                if (f.Name.StartsWith(@"classes\ci_", StringComparison.OrdinalIgnoreCase) && f.Is(".s") && obtainable.Contains(f.FileName)
                    && ScriptText.Get(f.Original, "type") == type)
                    result.Add(new Entity(f, AllyFeature.ItemName(f.FileName.Substring(3, f.FileName.Length - 5)), keys));
            return result;
        }

        public void Apply(GameData data, Profile profile)
        {
            foreach (Entity item in Armor(data))
            {
                Set(item, "armor", profile);
                foreach (string key in EnemyFeature.Resistances) Set(item, key, profile);
            }
            foreach (Entity item in Cure(data))
            {
                int works;
                if (!IsAntidote(item.File)) Set(item, "hp", profile);
                else if (profile.Values.TryGetValue(Profile.Key(item.File, Cures), out works) && works != item.Values[Cures])
                    item.Script.Text = ScriptText.Set(item.Script.Text, "hp", works, "type");
            }
        }

        private static void Set(Entity item, string key, Profile profile)
        {
            int wanted, original;
            item.Values.TryGetValue(key, out original);     // not set means 0
            if (profile.Values.TryGetValue(Profile.Key(item.File, key), out wanted) && wanted != original)
                item.Script.Text = ScriptText.Set(item.Script.Text, key, wanted, "type");
        }
    }
}
