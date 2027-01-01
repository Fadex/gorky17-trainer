using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace Gorky17Trainer
{
    // Armor to wear above, healing items below.
    internal sealed class ItemsTab : TrainerTab
    {
        private readonly OverrideGrid armor, healing;

        public ItemsTab() : base("Items")
        {
            var columns = new List<GridColumn> { new GridColumn { Key = "armor", Header = "Blocks per hit", Width = 80, Max = 99 } };
            for (int i = 0; i < EnemyFeature.Resistances.Length; i++)
                columns.Add(new GridColumn { Key = EnemyFeature.Resistances[i], Header = EnemyFeature.ResistanceNames[i], Kind = CellKind.Flag, Width = 57,
                    Icons = new[] { EnemyFeature.ResistanceIcons[i] } });
            armor = new OverrideGrid(columns.ToArray());
            healing = new OverrideGrid(
                new GridColumn { Key = "hp", Header = "Heals HP", Max = 999, CanAdd = false },
                new GridColumn { Key = ItemFeature.Cures, Header = "Cures", Kind = CellKind.Flag, CanAdd = false });

            armor.PictureRoom = healing.PictureRoom = new Size(48, 24);     // all rows fit the smallest window
            armor.PlainRow = healing.PlainRow = 19;
            armor.NameWidth = 112;
            healing.NameWidth = 145;

            // One pair of buttons for both, so only one of them may have a selection.
            armor.Enter += (s, e) => healing.ClearSelection();
            healing.Enter += (s, e) => armor.ClearSelection();

            var page = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1 };
            page.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            page.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            page.RowStyles.Add(new RowStyle(SizeType.Percent, 30));
            page.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            page.RowStyles.Add(new RowStyle(SizeType.Percent, 70));
            page.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            page.Controls.Add(Title("Armor and the immunities it gives"));
            page.Controls.Add(armor);
            page.Controls.Add(Title("Healing"));
            page.Controls.Add(healing);

            var bar = new FlowLayoutPanel { AutoSize = true, WrapContents = false };
            var selected = new Button { Text = "Reset selected", AutoSize = true };
            selected.Click += (s, e) => { armor.ResetSelected(); healing.ResetSelected(); };
            var all = new Button { Text = "Reset all", AutoSize = true };
            all.Click += (s, e) => { armor.ResetAll(); healing.ResetAll(); };
            bar.Controls.Add(selected);
            bar.Controls.Add(all);
            bar.Controls.Add(new Label
            {
                Text = "Yellow = changed. Gas antidotes do nothing in the original.",
                AutoSize = true, Margin = new Padding(8, 8, 0, 0), ForeColor = SystemColors.GrayText
            });
            page.Controls.Add(bar);
            Controls.Add(page);
        }

        private static Label Title(string text)
        {
            return new Label { Text = text, AutoSize = true, Margin = new Padding(3, 3, 3, 3), Font = new Font("Segoe UI", 9f, FontStyle.Bold) };
        }

        public void FixGasAntidotes()
        {
            healing.SetValue(ItemFeature.GasAntidotes, ItemFeature.Cures, 1);
        }

        public override void LoadData(GameData data, Profile profile)
        {
            armor.UseIcons(data.Pictures);
            armor.Picture = healing.Picture = (e, room) => ItemNotes.Picture(data, e.Script, room);
            armor.Note = healing.Note = e => ItemNotes.Wrap(data.Texts.Of(e.Script));
            armor.Load(ItemFeature.Armor(data), profile.Values);
            healing.Load(ItemFeature.Cure(data), profile.Values);
        }

        public override void Store(Profile profile)
        {
            armor.Store(profile.Values);
            healing.Store(profile.Values);
        }
    }
}
