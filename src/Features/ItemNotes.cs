using System;
using System.Collections.Generic;
using System.Drawing;

namespace Gorky17Trainer
{
    // What to show about an item when the mouse is over it: the game's description and the numbers its
    // inventory gives.
    internal static class ItemNotes
    {
        private const int LineLength = 60;
        private const int Strike = 8, TimeBomb = 9, Decoy = 18;     // "classType" of the weapons that ignore the hero's skill

        public static bool FollowsSkill(ScriptFile weapon)
        {
            int? type = ScriptText.Get(weapon.Original, "classType");
            return type != Strike && type != TimeBomb && type != Decoy;
        }

        // For EnemyFeature.Resistances, as the game's inventory calls them
        private static readonly string[] Protections =
            { "Fire", "Electricity", "Freezing", "Poison", "Energy", "Tranquilizing", "Attracting", "Flammable" };

        // values: the changes made on the other tabs
        public static string Of(GameData data, ScriptFile item, Dictionary<string, int> values)
        {
            string text = Wrap(data.Texts.Of(item)), numbers = item == null ? "" : Numbers(item, values);
            return text + (text == "" || numbers == "" ? "" : "\n") + numbers;
        }

        // The fist has its picture by another way than the scripts.
        public static Bitmap Picture(GameData data, ScriptFile item, Size room)
        {
            if (item == null) return null;
            string name = item.Is(".wpn") ? "fist" : AllyFeature.Value(item, "spriteFile").Trim('"');
            return name == "" ? null : data.Pictures.Small(@"icons\" + name + ".spr", 0, room);
        }

        private static string Numbers(ScriptFile item, Dictionary<string, int> values)
        {
            // The scripts say how much each class of armor holds off, the game shows what gets through.
            if (ScriptText.Get(item.Original, "max_damage") != null)
            {
                int damage = Value(item, "max_damage", values);
                if (damage == 0 || ScriptText.Get(item.Original, "classType") == Decoy) return "";
                return "Damage: " + damage
                    + "\nLight armor: " + (100 - Value(item, "lightArmor", values))
                    + "%\nMedium armor: " + (100 - Value(item, "mediumArmor", values))
                    + "%\nHeavy armor: " + (100 - Value(item, "heavyArmor", values)) + "%";
            }
            int armor = Value(item, "armor", values);
            if (armor > 0)
            {
                string result = "Blocks " + armor + " damage per hit";
                for (int i = 0; i < Protections.Length; i++)
                    if (Value(item, EnemyFeature.Resistances[i], values) != 0) result += "\n" + Protections[i] + " protection";
                return result;
            }
            int health = ItemFeature.IsAntidote(item.FileName) ? 0 : Value(item, "hp", values);
            if (health <= 0) return "";
            string extra = SideEffect(item);
            return "Heals " + health + (extra == "" ? "" : "\n" + extra);
        }

        public static string SideEffect(ScriptFile item)
        {
            if (item.FileName.Equals("ci_painkiller.s", StringComparison.OrdinalIgnoreCase)) return "Ends rage.";
            return item.FileName.Equals("ci_drugs.s", StringComparison.OrdinalIgnoreCase)
                ? "Rage: the next attack does double damage,\nbut a gun hits only half as often" : "";
        }

        private static int Value(ScriptFile item, string key, Dictionary<string, int> values)
        {
            int value;
            return values.TryGetValue(Profile.Key(item.FileName, key), out value) ? value : ScriptText.Get(item.Original, key) ?? 0;
        }

        public static string Wrap(string text)
        {
            string result = "";
            int length = 0;
            foreach (string word in text.Split(' '))
            {
                if (length > 0 && length + 1 + word.Length > LineLength)
                {
                    result += "\n";
                    length = 0;
                }
                else if (length > 0)
                {
                    result += " ";
                    length++;
                }
                result += word;
                length += word.Length;
            }
            return result;
        }
    }
}
