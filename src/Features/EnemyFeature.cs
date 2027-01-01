using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;

namespace Gorky17Trainer
{
    // A script and the original values it defines, shown as one row in a grid.
    internal sealed class Entity
    {
        public string File;     // script file name, used as the profile key
        public string Name;
        public ScriptFile Script;
        public readonly Dictionary<string, int> Values = new Dictionary<string, int>();

        public Entity(ScriptFile script, string name, params string[] keys)
        {
            Script = script;
            File = script.FileName;
            Name = name;
            foreach (string key in keys)
            {
                int? value = ScriptText.Get(script.Original, key);
                if (value != null) Values[key] = value.Value;
            }
        }
    }

    // Health, movement, armor and attack damage of the enemies. Immunities are applied by ImmunityFeature.
    internal sealed class EnemyFeature : IFeature
    {
        public static readonly string[] Resistances =
            { "prFire", "prElect", "prFreeze", "prGas", "prEnergy", "prTranq", "prDist", "prFlam" };
        public static readonly string[] ResistanceNames =
            { "Fire", "Electric", "Freeze", "Gas", "Energy", "Stun", "Distract", "Fuel" };
        public static readonly int[] ResistanceIcons = { 2, 3, 6, 8, 5, 7, 4, Pictogram.Fuel };     // frames of Icons; the game has none for fuel
        public static readonly int[] ArmorIcons = { 9, 10, 11 };
        public const string Icons = "fighterinfo.spr";

        private static readonly Regex OwnerLine = new Regex(
            @"^[ \t]*Owner[ \t]*=[ \t]*""([^""]*)""", RegexOptions.Multiline);

        public static List<Entity> Enemies(GameData data)
        {
            var result = new List<Entity>();
            foreach (ScriptFile c in IncludedClasses(data, "ft_", ".ftr", ".mtm"))
            {
                var enemy = new Entity(c, EnemyName(c.FileName), "max_hp", "armor", "walk_range");
                if (ScriptText.Get(c.Original, "moveLock") == 1) enemy.Values.Remove("walk_range");       // never moves
                if (!enemy.Values.ContainsKey("max_hp")) throw new InvalidDataException("Unexpected definition in " + c.Name + ".");
                Immunities known = Immunities.Find(c.FileName);
                if (known != null)
                {
                    for (int k = 0; k < Immunities.Keys.Length; k++) enemy.Values[Immunities.Keys[k]] = known.Value(k);
                    int armor;
                    enemy.Values.TryGetValue("armor", out armor);
                    enemy.Values["armor"] = Math.Max(armor, known.Armor);
                }
                result.Add(enemy);
            }
            result.Sort((a, b) => string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase));
            return result;
        }

        // Attacks are the wp_ classes used by weapon files; exploding barrels are scenery, not enemies.
        public static List<Entity> Attacks(GameData data)
        {
            var result = new List<Entity>();
            foreach (ScriptFile c in IncludedClasses(data, "wp_", ".wpn"))
            {
                if (c.FileName.Equals("wp_barrel_explode.ss", StringComparison.OrdinalIgnoreCase)) continue;
                var attack = new Entity(c, EnemyName(c.FileName), "max_damage");
                if (attack.Values.ContainsKey("max_damage")) result.Add(attack);
            }
            result.Sort((a, b) => string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase));
            return result;
        }

        // The attacks of every enemy, by the enemy's script: close ones first. Some enemies share one.
        public static Dictionary<string, List<Entity>> AttacksByEnemy(GameData data)
        {
            var fighters = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);       // archive|id to class
            foreach (ScriptFile f in data.Files)
                if (f.Is(".ftr") || f.Is(".mtm"))
                {
                    string cls = IncludedClass(f, "ft_");
                    if (cls != null) fighters[f.Archive + "|" + f.FileName.Substring(0, f.FileName.Length - 4)] = cls;
                }
            var attacks = new Dictionary<string, Entity>(StringComparer.OrdinalIgnoreCase);
            foreach (Entity attack in Attacks(data)) attacks[attack.File] = attack;

            var result = new Dictionary<string, List<Entity>>(StringComparer.OrdinalIgnoreCase);
            foreach (ScriptFile f in data.Files)
            {
                if (!f.Is(".wpn")) continue;
                Match owner = OwnerLine.Match(f.Original);
                string enemy, cls = IncludedClass(f, "wp_");
                if (!owner.Success || cls == null || !attacks.ContainsKey(cls) || AttackInfo.First(cls) != cls || !fighters.TryGetValue(f.Archive + "|" + owner.Groups[1].Value, out enemy)) continue;
                List<Entity> own;
                if (!result.TryGetValue(enemy, out own)) result[enemy] = own = new List<Entity>();
                if (!own.Contains(attacks[cls])) own.Add(attacks[cls]);
            }
            foreach (List<Entity> own in result.Values)
                own.Sort((a, b) => AttackInfo.IsRanged(a) != AttackInfo.IsRanged(b) ? (AttackInfo.IsRanged(a) ? 1 : -1)
                    : string.Compare(a.File, b.File, StringComparison.OrdinalIgnoreCase));
            return result;
        }

        private static string IncludedClass(ScriptFile f, string prefix)
        {
            foreach (Match m in GameData.Include.Matches(f.Original))
                if (m.Groups[1].Value.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) return m.Groups[1].Value;
            return null;
        }

        public void Apply(GameData data, Profile profile)
        {
            ApplyDefences(data, profile);
            ApplyDamage(data, profile);
        }

        private static void ApplyDefences(GameData data, Profile profile)
        {
            // original values of everything changed, per class
            var changed = new Dictionary<string, Dictionary<string, int>>(StringComparer.OrdinalIgnoreCase);
            foreach (Entity enemy in Enemies(data))
            {
                var before = new Dictionary<string, int>();
                int wanted;

                int health = enemy.Values["max_hp"];
                if (!profile.Values.TryGetValue(Profile.Key(enemy.File, "max_hp"), out wanted))
                    wanted = Profile.Scale(health, profile.HealthPercent, profile.HealthStep);
                if (wanted != health)
                {
                    Set(enemy, "hp", Math.Max(1, wanted));
                    Set(enemy, "max_hp", Math.Max(1, wanted));
                    before["hp"] = before["max_hp"] = health;
                }

                int armor;
                enemy.Values.TryGetValue("armor", out armor);        // not set means 0
                if (profile.Values.TryGetValue(Profile.Key(enemy.File, "armor"), out wanted) && wanted != armor)
                {
                    Set(enemy, "armor", wanted);
                    before["armor"] = armor;
                }
                int range;
                if (enemy.Values.TryGetValue("walk_range", out range) && profile.Values.TryGetValue(Profile.Key(enemy.File, "walk_range"), out wanted) && wanted != range)
                {
                    Set(enemy, "walk_range", wanted);
                    before["walk_range"] = range;
                }
                if (before.Count > 0) changed[enemy.File] = before;
            }

            // An ally sharing an enemy class (Lamare, Medusa) keeps the original values.
            // The lines go right after the include, so the ally's own settings still win.
            foreach (ScriptFile f in data.Files)
            {
                if (!f.Is(".hro")) continue;
                foreach (Match m in GameData.Include.Matches(f.Text))
                {
                    Dictionary<string, int> before;
                    if (!changed.TryGetValue(m.Groups[1].Value, out before)) continue;
                    string pin = "";
                    foreach (var p in before) pin += "\r\n    " + p.Key + " = " + p.Value + ";";
                    f.Text = f.Text.Insert(m.Index + m.Length, pin);
                    break;
                }
            }
        }

        private static void Set(Entity e, string key, int value)
        {
            e.Script.Text = ScriptText.Set(e.Script.Text, key, value, "max_hp");
        }

        private static void ApplyDamage(GameData data, Profile profile)
        {
            var attacks = new Dictionary<string, Entity>(StringComparer.OrdinalIgnoreCase);
            var changed = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (Entity attack in Attacks(data))
            {
                attacks[attack.File] = attack;
                int original = attack.Values["max_damage"], wanted;
                if (!profile.Values.TryGetValue(Profile.Key(AttackInfo.First(attack.File), "max_damage"), out wanted))
                    wanted = Profile.Scale(original, profile.DamagePercent, profile.DamageStep);
                if (wanted == original) continue;

                attack.Script.Text = ScriptText.Set(attack.Script.Text, "max_damage", wanted, "max_damage");
                changed.Add(attack.File);
            }

            // Allies (files in the same folder as a .hro named like the owner) keep the original damage.
            var allies = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (ScriptFile f in data.Files)
                if (f.Is(".hro")) allies.Add(f.Archive + "|" + f.FileName.Substring(0, f.FileName.Length - 4));

            foreach (ScriptFile f in data.Files)
            {
                if (!f.Is(".wpn")) continue;
                Match owner = OwnerLine.Match(f.Original);
                if (!owner.Success || !allies.Contains(f.Archive + "|" + owner.Groups[1].Value)) continue;
                foreach (Match m in GameData.Include.Matches(f.Text))
                {
                    if (!changed.Contains(m.Groups[1].Value)) continue;
                    string pin = "";
                    foreach (var p in attacks[m.Groups[1].Value].Values) pin += "\r\n    " + p.Key + " = " + p.Value + ";";
                    f.Text = f.Text.Insert(m.Index + m.Length, pin);
                    break;
                }
            }
        }

        // An enemy class is one that a computer-controlled fighter (.ftr) or a transformation (.mtm)
        // includes; an attack class is one that a weapon file (.wpn) includes.
        private static List<ScriptFile> IncludedClasses(GameData data, string prefix, params string[] extensions)
        {
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var result = new List<ScriptFile>();
            foreach (ScriptFile f in data.Files)
            {
                if (!Array.Exists(extensions, f.Is)) continue;
                foreach (Match m in GameData.Include.Matches(f.Original))
                {
                    string name = m.Groups[1].Value;
                    ScriptFile c = data.Class(name);
                    if (c != null && name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) && seen.Add(name))
                        result.Add(c);
                }
            }
            if (result.Count == 0) throw new InvalidDataException("No enemy definitions found in the game data.");
            return result;
        }

        public static string EnemyName(string file)
        {
            return Bestiary.Name(Kind(file));
        }

        // Without ft_ or wp_ and the extension
        public static string Kind(string file) { return Path.GetFileNameWithoutExtension(file).Substring(3); }
    }
}
