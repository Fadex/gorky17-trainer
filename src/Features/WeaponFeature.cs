using System;
using System.Collections.Generic;

namespace Gorky17Trainer
{
    internal sealed class WeaponStat
    {
        public string Key, Label;
        public int Min = 0, Max = 9999;
        public bool CanAdd;     // may be edited even when the weapon's script does not set it
    }

    // Statistics of the weapons the heroes can get. The scripts of some also mention min_damage, range,
    // effect_time and the like, but the game never uses those.
    internal sealed class WeaponFeature : IFeature
    {
        public static readonly WeaponStat[] StatList =
        {
            new WeaponStat { Key = "max_damage", Label = "Damage" },
            new WeaponStat { Key = "lightArmor", Label = "Light armor", CanAdd = true },
            new WeaponStat { Key = "mediumArmor", Label = "Medium armor", CanAdd = true },
            new WeaponStat { Key = "heavyArmor", Label = "Heavy armor", CanAdd = true },
            new WeaponStat { Key = Recharge, Label = "Recharge (turns)", Min = 1, Max = 9 }
        };

        // Weapons without ammunition need time between shots: 3 means every third turn. The number is not in
        // the scripts but in the exe, as the operand of "mov dword [ecx+1AB4h], turns" in each weapon's own class.
        private const string Recharge = "recharge";

        private sealed class RechargeTime { public string File; public int Turns, Address; }
        private static readonly RechargeTime[] RechargeTimes =
        {
            new RechargeTime { File = "cw_flame_thrower.s", Turns = 3, Address = 0x4B7646 },
            new RechargeTime { File = "cw_ion_rifle.s", Turns = 4, Address = 0x4B8496 },
            new RechargeTime { File = "cw_blaster.s", Turns = 3, Address = 0x4B89E6 },
            new RechargeTime { File = "cw_shocker.s", Turns = 4, Address = 0x4B9CA6 },
            new RechargeTime { File = "cw_nitrogen_thrower.s", Turns = 3, Address = 0x4BBC56 }
        };

        private static RechargeTime RechargeOf(string file)
        {
            return Array.Find(RechargeTimes, r => r.File.Equals(file, StringComparison.OrdinalIgnoreCase));
        }

        public static List<Entity> Weapons(GameData data)
        {
            var keys = Array.ConvertAll(StatList, s => s.Key);
            var result = new List<Entity>();
            HashSet<string> obtainable = Loot.Obtainable(data);
            foreach (ScriptFile f in data.Files)
            {
                bool fist = f.Name.Equals(@"gamestart\gs_fist_all.wpn", StringComparison.OrdinalIgnoreCase);
                bool weapon = f.Name.StartsWith(@"classes\cw_", StringComparison.OrdinalIgnoreCase) && f.Is(".s")
                    && obtainable.Contains(f.FileName);
                if (!fist && !weapon) continue;
                string name = fist ? "Fist" : AllyFeature.ItemName(f.FileName.Substring(3, f.FileName.Length - 5));
                var entity = new Entity(f, name, keys);
                RechargeTime recharge = RechargeOf(f.FileName);
                if (recharge != null) entity.Values[Recharge] = recharge.Turns;
                if (entity.Values.ContainsKey("max_damage")) result.Add(entity);
            }
            result.Sort((a, b) => string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase));
            return result;
        }

        // Whether the program file sets the original recharge times at these addresses, moved by "shift".
        public static bool HasRechargeTimes(byte[] exe, int shift)
        {
            foreach (RechargeTime r in RechargeTimes)
            {
                var code = new List<byte> { 0xC7, 0x81, 0xB4, 0x1A, 0x00, 0x00 };   // mov dword [ecx+1AB4h], turns / ret
                code.AddRange(BitConverter.GetBytes(r.Turns));
                code.Add(0xC3);
                int at = r.Address + shift - 6;
                if (at < 0 || at + code.Count > exe.Length) return false;
                for (int i = 0; i < code.Count; i++) if (exe[at + i] != code[i]) return false;
            }
            return true;
        }

        public void Apply(GameData data, Profile profile)
        {
            foreach (Entity weapon in Weapons(data))
                foreach (WeaponStat stat in StatList)
                {
                    int wanted, original;
                    if (!profile.Values.TryGetValue(Profile.Key(weapon.File, stat.Key), out wanted)) continue;
                    bool defined = weapon.Values.TryGetValue(stat.Key, out original);
                    if (wanted == original || (!defined && !stat.CanAdd)) continue;
                    if (stat.Key == Recharge)
                    {
                        data.Exe.Write(RechargeOf(weapon.File).Address + data.Exe.Version.ClassShift, BitConverter.GetBytes(Math.Max(stat.Min, Math.Min(stat.Max, wanted))));
                        continue;
                    }
                    weapon.Script.Text = ScriptText.Set(weapon.Script.Text, stat.Key, wanted, "max_damage");
                }
        }
    }
}
