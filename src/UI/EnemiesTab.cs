using System.Collections.Generic;
using System.Windows.Forms;

namespace Gorky17Trainer
{
    internal sealed class EnemiesTab : TrainerTab
    {
        private static readonly string[] Armor = { "Light", "Medium", "Heavy" };

        private readonly OverrideGrid grid;

        public EnemiesTab(PercentPanel health, PercentPanel damage) : base("Enemies")
        {
            var columns = new List<GridColumn>
            {
                new GridColumn { Key = "max_hp", Header = "Original HP", Kind = CellKind.Original, Width = 58 },
                new GridColumn { Key = "max_hp", Header = "HP", Min = 1, Max = 99999, Width = 50,
                    Baseline = v => Profile.Scale(v, health.Percent, health.Step) },
                new GridColumn { Key = "walk_range", Header = "Movement", Min = 1, Max = 20, CanAdd = false, Missing = "\u2013", MissingNote = "Never moves", Width = 68 },
                new GridColumn { Header = "Attack", Kind = CellKind.Marks, Part = true, Width = 64,
                    Marks = AttackInfo.Icons, Words = AttackInfo.Words, Tip = AttackInfo.Note },
                new GridColumn { Key = "max_damage", Header = "Original damage", Kind = CellKind.Original, Part = true, Width = 62 },
                new GridColumn { Key = "max_damage", Header = "Damage", Part = true, Width = 62,
                    Baseline = v => Profile.Scale(v, damage.Percent, damage.Step) },
                new GridColumn { Key = "armor", Header = "Armor", Kind = CellKind.Choice, Choices = Armor, Width = 98, Icons = EnemyFeature.ArmorIcons }
            };
            for (int i = 0; i < EnemyFeature.Resistances.Length; i++)
                columns.Add(new GridColumn
                {
                    Key = EnemyFeature.Resistances[i], Header = EnemyFeature.ResistanceNames[i], Kind = CellKind.Flag, CanAdd = false, Width = 50,
                    Icons = new[] { EnemyFeature.ResistanceIcons[i] }
                });
            grid = new OverrideGrid(columns.ToArray()) { NameWidth = 108 };
            health.Changed += grid.Follow;
            damage.Changed += grid.Follow;

            // docking order: last added is docked first
            Controls.Add(grid.WithToolbar("Yellow = changed. HP and damage follow the sliders unless set here."));
            PercentPanel lower = damage.Twin("Enemy damage");
            lower.Padding = new Padding(0, 0, 0, 7);
            Controls.Add(lower);
            Controls.Add(health.Twin("Enemy health"));
        }

        public override void LoadData(GameData data, Profile profile)
        {
            grid.UseIcons(data.Pictures);
            grid.Picture = (e, room) => Bestiary.Picture(data.Pictures, EnemyFeature.Kind(e.File), room);
            Dictionary<string, List<Entity>> attacks = EnemyFeature.AttacksByEnemy(data);
            List<Entity> own;
            grid.Load(EnemyFeature.Enemies(data), profile.Values, e => attacks.TryGetValue(e.File, out own) ? own : null);
        }

        public override void LookLike(TrainerTab old) { ScrollLike(grid, ((EnemiesTab)old).grid); }

        public override void Store(Profile profile)
        {
            grid.Store(profile.Values);
        }
    }
}
