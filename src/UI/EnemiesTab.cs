using System.Collections.Generic;
using System.Windows.Forms;

namespace Gorky17Trainer
{
    internal sealed class EnemiesTab : TrainerTab
    {
        private static readonly string[] Armor = { "Light", "Medium", "Heavy" };

        private const string Hint = "Yellow = changed. HP and damage follow the sliders unless set here.";

        private readonly OverrideGrid defences;
        private readonly OverrideGrid attacks;

        public EnemiesTab(PercentPanel health, PercentPanel damage) : base("Enemies")
        {
            var columns = new List<GridColumn>
            {
                new GridColumn { Key = "max_hp", Header = "Original HP", Kind = CellKind.Original },
                new GridColumn { Key = "max_hp", Header = "HP", Min = 1, Max = 99999,
                    Baseline = v => Profile.Scale(v, health.Percent, health.Step) },
                new GridColumn { Key = "armor", Header = "Armor", Kind = CellKind.Choice, Choices = Armor, Width = 102, Icons = EnemyFeature.ArmorIcons }
            };
            for (int i = 0; i < EnemyFeature.Resistances.Length; i++)
                columns.Add(new GridColumn
                {
                    Key = EnemyFeature.Resistances[i], Header = EnemyFeature.ResistanceNames[i], Kind = CellKind.Flag, CanAdd = false, Width = 60,
                    Icons = new[] { EnemyFeature.ResistanceIcons[i] }
                });
            defences = new OverrideGrid(columns.ToArray());

            attacks = new OverrideGrid(
                new GridColumn { Key = "max_damage", Header = "Original damage", Kind = CellKind.Original, Width = 90 },
                new GridColumn { Key = "max_damage", Header = "Damage", Width = 90,
                    Baseline = v => Profile.Scale(v, damage.Percent, damage.Step) });

            health.Changed += defences.Fill;
            damage.Changed += attacks.Fill;

            var pages = new TabControl { Dock = DockStyle.Fill };
            pages.TabPages.Add(Page("Health, armor, immunities",
                defences.WithToolbar(Hint), health.Twin("Enemy health")));
            pages.TabPages.Add(Page("Attacks",
                attacks.WithToolbar(Hint), damage.Twin("Enemy damage")));
            Controls.Add(pages);
        }

        private static TabPage Page(string title, Control content, Control slider)
        {
            var page = new TabPage(title) { UseVisualStyleBackColor = true, Padding = new Padding(4) };
            page.Controls.Add(content);
            page.Controls.Add(slider);
            return page;
        }

        public override void LoadData(GameData data, Profile profile)
        {
            defences.UseIcons(data.Pictures);
            defences.Picture = attacks.Picture = (e, room) => Bestiary.Picture(data.Pictures, EnemyFeature.Kind(e.File), room);
            defences.Load(EnemyFeature.Enemies(data), profile.Values);
            attacks.Load(EnemyFeature.Attacks(data), profile.Values);
        }

        public override void Store(Profile profile)
        {
            defences.Store(profile.Values);
            attacks.Store(profile.Values);
        }
    }
}
