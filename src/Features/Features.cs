using System.IO;

namespace Gorky17Trainer
{
    // A group of game changes. To add one, implement this,
    // list it below, and give it a tab (see UI\TrainerTab.cs).
    internal interface IFeature
    {
        void Apply(GameData data, Profile profile);
    }

    internal static class Features
    {
        public static readonly IFeature[] All =
        {
            new EnemyFeature(), new ImmunityFeature(), new StunFeature(), new AllyFeature(), new WeaponFeature(),
            new ItemFeature(), new LootFeature(), new BattleFeature()
        };

        public static string PrettyName(string fileName)
        {
            string n = Path.GetFileNameWithoutExtension(fileName).Replace('_', ' ');
            return n.Length == 0 ? n : char.ToUpperInvariant(n[0]) + n.Substring(1);
        }
    }
}
