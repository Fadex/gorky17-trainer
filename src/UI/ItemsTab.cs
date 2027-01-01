using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace Gorky17Trainer
{
    // Armor to wear and healing items on the left, key items on the right.
    internal sealed class ItemsTab : TrainerTab
    {
        private const int LowRow = 26, HighRow = 40;

        private readonly OverrideGrid armor, healing, keys;
        private readonly TableLayoutPanel left;
        private GameData data;

        public ItemsTab() : base("Items")
        {
            var columns = new List<GridColumn> { new GridColumn { Key = "armor", Header = "Blocks per hit", Width = 58, Max = 99 } };
            for (int i = 0; i < EnemyFeature.Resistances.Length; i++)
                columns.Add(new GridColumn { Key = EnemyFeature.Resistances[i], Header = EnemyFeature.ResistanceNames[i], Kind = CellKind.Flag, Width = 50,
                    Icons = new[] { EnemyFeature.ResistanceIcons[i] } });
            armor = new OverrideGrid(columns.ToArray());
            healing = new OverrideGrid(
                new GridColumn { Key = "hp", Header = "Heals HP", Width = 64, Max = 999, CanAdd = false },
                new GridColumn { Key = ItemFeature.Cures, Header = "Cures", Kind = CellKind.Flag, Width = 50, CanAdd = false },
                new GridColumn { Header = "Description", Kind = CellKind.Text, Width = 90, Fill = true, Words = Describe, Tip = e => ItemNotes.SideEffect(e.Script) });
            keys = new OverrideGrid(new GridColumn { Header = "Description", Kind = CellKind.Text, Width = 84, Fill = true, Words = Describe });

            armor.PictureRoom = healing.PictureRoom = keys.PictureRoom = new Size(56, LowRow);
            armor.NameWidth = 100;
            keys.NameWidth = 112;
            healing.NameWidth = 148;

            // One pair of buttons for both, so only one of them may have a selection. Key items have nothing to select.
            armor.Enter += (s, e) => healing.ClearSelection();
            healing.Enter += (s, e) => armor.ClearSelection();
            keys.SelectionChanged += (s, e) => keys.ClearSelection();

            left = Column();
            left.Controls.Add(Title("Armor and the immunities it gives"));
            left.Controls.Add(armor);
            left.Controls.Add(Title("Healing"));
            left.Controls.Add(healing);
            left.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            left.RowStyles.Add(new RowStyle(SizeType.Absolute, 130));
            left.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            left.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            TableLayoutPanel right = Column();
            right.Controls.Add(Title("Key items"));
            right.Controls.Add(keys);
            right.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            right.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            left.SizeChanged += (s, e) => FitRows();
            foreach (OverrideGrid grid in new[] { armor, healing, keys }) grid.ColumnHeadersHeightChanged += (s, e) => FitRows();

            var page = Column();
            page.ColumnCount = 2;
            page.ColumnStyles.Clear();
            page.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 61));
            page.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 39));
            page.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            page.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            page.Controls.Add(left, 0, 0);
            page.Controls.Add(right, 1, 0);

            var bar = Later.Hold(new FlowLayoutPanel { AutoSize = true, WrapContents = false });
            var selected = new Button { Text = "Reset selected", AutoSize = true };
            selected.Click += (s, e) => { armor.ResetSelected(); healing.ResetSelected(); };
            var all = new Button { Text = "Reset all", AutoSize = true };
            all.Click += (s, e) => { armor.ResetAll(); healing.ResetAll(); };
            bar.Controls.Add(selected);
            bar.Controls.Add(all);
            bar.Controls.Add(new Label
            {
                Text = "Yellow = changed. Gas antidotes do nothing in the original.",
                AutoSize = true, Margin = new Padding(8, 8, 0, 0), ForeColor = Theme.Faint
            });
            page.Controls.Add(bar, 0, 1);
            page.SetColumnSpan(bar, 2);
            Controls.Add(page);
        }

        private static TableLayoutPanel Column()
        {
            var panel = Later.Hold(new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, Margin = Padding.Empty });
            panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            return panel;
        }

        private string Describe(Entity item) { return data == null ? "" : data.Texts.Of(item.Script); }

        // The rows share the height there is.
        private void FitRows()
        {
            if (armor.Rows.Count == 0 || left.Height < 50) return;
            float scale = Zoom.Scale();
            int armorHead = armor.ColumnHeadersHeight, titles = 2 * (Font.Height + 12);
            int bar = armor.TooNarrow ? SystemInformation.HorizontalScrollBarHeight : 0;
            int room = left.Height - bar - titles - armorHead - healing.ColumnHeadersHeight - (int)(16 * scale);
            int row = Limit(room / (armor.Rows.Count + healing.Rows.Count), scale);
            armor.SetRows(row);
            healing.SetRows(row);
            left.RowStyles[1].Height = armorHead + armor.Rows.Count * row + armor.Margin.Vertical + 3 + bar;
            if (keys.Rows.Count > 0)
                keys.SetRows(Limit((left.Height - titles / 2 - keys.ColumnHeadersHeight - (int)(10 * scale)) / keys.Rows.Count, scale));
        }

        private static int Limit(int row, float scale) { return (int)System.Math.Max(LowRow * scale, System.Math.Min(HighRow * scale, row)); }

        private static Label Title(string text)
        {
            return new Label { Text = text, AutoSize = true, Margin = new Padding(3, 3, 3, 3), Font = Zoom.Font(9f, FontStyle.Bold) };
        }

        public void FixGasAntidotes()
        {
            healing.SetValue(ItemFeature.GasAntidotes, ItemFeature.Cures, 1);
        }

        public override void LoadData(GameData data, Profile profile)
        {
            this.data = data;
            armor.UseIcons(data.Pictures);
            armor.Picture = healing.Picture = keys.Picture = (e, room) => ItemNotes.Picture(data, e.Script, room);
            armor.Note = e => ItemNotes.Wrap(data.Texts.Of(e.Script));
            armor.Load(ItemFeature.Armor(data), profile.Values);
            healing.Load(ItemFeature.Cure(data), profile.Values);
            keys.Load(ItemFeature.KeyItems(data), profile.Values);
            FitRows();
        }

        public override void Store(Profile profile)
        {
            armor.Store(profile.Values);
            healing.Store(profile.Values);
        }
    }
}
