using System;
using System.Collections.Generic;
using System.Drawing;

namespace Gorky17Trainer
{
    // What kind of damage a weapon does and what else it does. The kind is the "type" in its script; the rest is built
    // into gorky17.exe per "classType".
    internal static class WeaponInfo
    {
        private sealed class Kind
        {
            public int Type, Icon;
            public string Name, Note;
        }

        private const string Unstoppable = "No enemy is immune to it.";

        // Named like the immunities that stop them
        private static readonly Kind[] Kinds =
        {
            new Kind { Type = 1, Icon = 2, Name = "Fire", Note = "Does nothing to enemies immune to fire." },
            new Kind { Type = 2, Icon = 6, Name = "Freeze", Note = "Does nothing to enemies immune to freezing." },
            new Kind { Type = 4, Icon = 8, Name = "Gas", Note = "Immunity to gas stops the poison, but not the damage." },
            new Kind { Type = 6, Icon = Pictogram.Bullet, Name = "Bullet", Note = Unstoppable },
            new Kind { Type = 7, Icon = Pictogram.Melee, Name = "Physical", Note = Unstoppable },
            new Kind { Type = 9, Icon = 7, Name = "Stun", Note = "Does nothing to enemies immune to stun." },
            new Kind { Type = 11, Icon = 5, Name = "Energy", Note = "Does nothing to enemies immune to energy." },
            new Kind { Type = 13, Icon = Pictogram.Bomb, Name = "Blast", Note = Unstoppable },
            new Kind { Type = 14, Icon = Pictogram.Fuel, Name = "Fuel", Note = "Does nothing to enemies immune to fuel." }
        };

        // classType, its marks (see below), anything special. Others only hit whoever stands next to the hero.
        private static readonly object[][] Table =
        {
            new object[] { 1, "rlm", "" }, new object[] { 2, "rlm", "" }, new object[] { 3, "rsm", "" }, new object[] { 4, "rab", "" },
            new object[] { 5, "ral", "" }, new object[] { 6, "ra", "Goes through everything in a line." }, new object[] { 7, "ra", "" },
            new object[] { 8, "ra", "Reaches the whole battlefield." }, new object[] { 9, "al", "Is set next to the hero and goes off later." },
            new object[] { 11, "ral", "" }, new object[] { 12, "rm", "" }, new object[] { 13, "ral", "" }, new object[] { 14, "rlm", "" },
            new object[] { 15, "rab", "" }, new object[] { 16, "rab", "The ground keeps burning." }, new object[] { 19, "f", "Frozen enemies take 50% more damage." },
            new object[] { 20, "ru", "" }, new object[] { 21, "l", "" }, new object[] { 22, "ras", "" }, new object[] { 23, "rag", "" }, new object[] { 24, "s", "" }
        };

        // These have columns of their own: b = sets on fire, l = lights only what is soaked in fuel, m = can miss.
        // Mark, its icon, its name, the text for the mouse over it. In the order they are shown.
        private static readonly object[][] Marks =
        {
            new object[] { "r", Pictogram.Ranged, "ranged", "Ranged" },
            new object[] { "a", Pictogram.Area, "area", "Area of effect" },
            new object[] { "s", 7, "stun", "Stuns" },
            new object[] { "g", 8, "gas", "Poisons with gas" },
            new object[] { "f", 6, "freeze", "Freezes" },
            new object[] { "u", Pictogram.Fuel, "fuel", "Soaks in fuel, which fire then lights" }
        };

        private static Kind KindOf(Entity weapon)
        {
            int? type = ScriptText.Get(weapon.Script.Original, "type");
            return Array.Find(Kinds, k => k.Type == type);
        }

        public static int[] KindIcon(Entity weapon)
        {
            Kind kind = KindOf(weapon);
            return kind == null ? new int[0] : new[] { kind.Icon };
        }

        public static string KindName(Entity weapon)
        {
            Kind kind = KindOf(weapon);
            return kind == null ? "" : kind.Name;
        }

        public static string KindNote(Entity weapon)
        {
            Kind kind = KindOf(weapon);
            return kind == null ? "" : kind.Note;
        }

        private static object[] RowOf(Entity weapon)
        {
            int? type = ScriptText.Get(weapon.Script.Original, "classType");
            return Array.Find(Table, r => (int)r[0] == type);
        }

        private static List<object[]> Of(Entity weapon)
        {
            object[] row = RowOf(weapon);
            string marks = row == null ? "" : (string)row[1];
            var result = new List<object[]>();
            // A bomb that is set down is neither.
            if (!marks.Contains("r") && !marks.Contains("a")) result.Add(new object[] { "", Pictogram.Melee, "melee", "Melee" });
            foreach (object[] mark in Marks) if (marks.Contains((string)mark[0])) result.Add(mark);
            return result;
        }

        private static bool Has(Entity weapon, string mark)
        {
            object[] row = RowOf(weapon);
            return row != null && ((string)row[1]).Contains(mark);
        }

        public static int[] MissIcon(Entity weapon) { return Has(weapon, "m") ? new[] { Pictogram.Tick } : new int[0]; }
        public static string MissWord(Entity weapon) { return Has(weapon, "m") ? "yes" : ""; }
        public static string MissNote(Entity weapon) { return Has(weapon, "m") ? "Can miss, depending on accuracy" : "Never misses"; }

        public static int[] IgniteIcon(Entity weapon)
        {
            return Has(weapon, "b") ? new[] { 2 } : Has(weapon, "l") ? new[] { Pictogram.Match } : new int[0];
        }

        public static string IgniteWord(Entity weapon) { return Has(weapon, "b") ? "yes" : Has(weapon, "l") ? "fuel" : ""; }

        public static string IgniteNote(Entity weapon)
        {
            return Has(weapon, "b") ? "Sets on fire" : Has(weapon, "l") ? "Lights only enemies soaked in fuel" : "";
        }

        // What it is loaded with, null if nothing
        private static ScriptFile AmmoOf(GameData data, Entity weapon)
        {
            string number = AllyFeature.Value(weapon.Script, "ammoUsed");
            if (number == "" || number == "0" || number == "-1") return null;
            return data.Files.Find(f => f.Name.StartsWith(@"classes\ca_", StringComparison.OrdinalIgnoreCase) && f.Is(".s")
                && AllyFeature.Value(f, "nameID") == number);
        }

        // Thrown, set down or called in: the weapon itself is gone.
        private static bool Once(Entity weapon) { return AllyFeature.Value(weapon.Script, "ammoUsed") == "-1"; }

        public static string Supply(GameData data, Entity weapon)
        {
            if (WeaponFeature.Recharges(weapon.File)) return "Rechargeable";
            if (Once(weapon)) return "Single use";
            ScriptFile ammo = AmmoOf(data, weapon);
            return ammo == null ? "Not needed" : AllyFeature.ItemName(ammo.FileName.Substring(3, ammo.FileName.Length - 5));
        }

        public static Bitmap SupplyPicture(GameData data, Entity weapon, Size room)
        {
            if (WeaponFeature.Recharges(weapon.File)) return Pictogram.Get(data.Pictures, Pictogram.Charge);
            if (Once(weapon)) return Pictogram.Get(data.Pictures, Pictogram.Once);
            ScriptFile ammo = AmmoOf(data, weapon);
            return ammo == null ? Pictogram.Get(data.Pictures, Pictogram.Endless) : ItemNotes.Picture(data, ammo, room);
        }

        public static string SupplyNote(GameData data, Entity weapon)
        {
            if (WeaponFeature.Recharges(weapon.File)) return "Needs some turns between uses";
            if (Once(weapon)) return "Gone after one use";
            ScriptFile ammo = AmmoOf(data, weapon);
            return ammo == null ? "Can be used every turn" : ItemNotes.Wrap(data.Texts.Of(ammo));
        }

        public static int[] Icons(Entity weapon) { return Of(weapon).ConvertAll(m => (int)m[1]).ToArray(); }

        // For a game without pictures
        public static string Words(Entity weapon)
        {
            return string.Join(", ", Of(weapon).ConvertAll(m => (string)m[2]).ToArray());
        }

        public static string Note(Entity weapon)
        {
            List<string> lines = Of(weapon).ConvertAll(m => (string)m[3]);
            object[] row = RowOf(weapon);
            if (row != null && (string)row[2] != "") lines.Add((string)row[2]);
            return string.Join("\n", lines.ToArray());
        }
    }
}
