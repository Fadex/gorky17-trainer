using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace Gorky17Trainer
{
    // Chests in story order.
    internal sealed class LootTab : TrainerTab
    {
        private readonly DataGridView grid = new DataGridView();
        private readonly CheckBox show = new CheckBox();
        private readonly Label state = new Label();

        private readonly Dictionary<string, LootChoice> choices = new Dictionary<string, LootChoice>(StringComparer.OrdinalIgnoreCase);

        private readonly Dictionary<string, LootChoice> extras = new Dictionary<string, LootChoice>(StringComparer.OrdinalIgnoreCase);

        private readonly Dictionary<string, int> more = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

        // Randomises with the options of the first tab.
        public LootTab(SetupTab setup) : base("Loot")
        {
            var bar = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, WrapContents = true };
            show.Text = "Show new contents (spoilers)";
            show.AutoSize = true;
            show.CheckedChanged += (s, e) => { grid.Columns[4].Visible = show.Checked; };
            state.AutoSize = true;
            state.Margin = new Padding(12, 7, 3, 3);
            show.Margin = new Padding(12, 6, 3, 3);
            bar.Controls.AddRange(new Control[] { Buttons(setup.RollLoot, LootRandomizer.Clear), show, state });

            grid.Dock = DockStyle.Fill;
            grid.ReadOnly = true;
            grid.AllowUserToAddRows = grid.AllowUserToDeleteRows = grid.AllowUserToResizeRows = false;
            grid.RowHeadersVisible = false;
            grid.BackgroundColor = SystemColors.Window;
            grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            grid.AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.AllCells;
            grid.DefaultCellStyle.WrapMode = DataGridViewTriState.True;
            Column("When", 80);
            Column("Chest", 100);
            Column("Value", 50);
            Column("Original contents", 220);
            Column("New contents", 220);
            grid.Columns[4].Visible = false;

            Controls.Add(grid);
            Controls.Add(bar);
        }

        private void Column(string header, int weight)
        {
            grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = header, FillWeight = weight, SortMode = DataGridViewColumnSortMode.NotSortable });
        }

        public override void LoadData(GameData data, Profile profile)
        {
            choices.Clear();
            foreach (var p in profile.Loot) choices[p.Key] = p.Value;
            extras.Clear();
            foreach (var p in profile.ExtraLoot) extras[p.Key] = p.Value;
            more.Clear();
            foreach (var p in profile.MoreLoot) more[p.Key] = p.Value;

            int top = grid.FirstDisplayedScrollingRowIndex;
            grid.Rows.Clear();
            int changed = 0;
            foreach (Chest chest in Chest.All(data))
            {
                var before = new List<string>();
                var kinds = new List<string>();     // the new ones; the game gets one stack of each
                var amounts = new List<int>();
                Action<string, int> add = (cls, amount) =>
                {
                    int i = kinds.FindIndex(k => k.Equals(cls, StringComparison.OrdinalIgnoreCase));
                    if (i < 0)
                    {
                        kinds.Add(cls);
                        amounts.Add(amount);
                    }
                    else amounts[i] += amount;
                };
                foreach (LootSlot slot in chest.Slots)
                {
                    LootChoice now;
                    if (!choices.TryGetValue(slot.Ids[0], out now)) now = new LootChoice(slot.Class, slot.Count);
                    before.Add(Loot.Describe(slot.Class, Loot.Amount(slot, slot.Class, slot.Count)));
                    int added;
                    more.TryGetValue(slot.Ids[0], out added);
                    if (now.Class != Loot.Nothing) add(now.Class, Loot.Amount(slot, now.Class, now.Count, added));
                }
                LootChoice extra;
                if (extras.TryGetValue(Profile.Key(chest.Level, chest.FileName), out extra))
                    add(extra.Class, extra.Count);
                var after = new List<string>();
                for (int i = 0; i < kinds.Count; i++) after.Add(Loot.Describe(kinds[i], amounts[i]));
                string old = string.Join(", ", before.ToArray()), current = string.Join(", ", after.ToArray());
                int row = grid.Rows.Add(Chest.Phases[chest.Phase], chest.Where + (chest.CanMiss ? " (easy to miss)" : ""), chest.Rating, old, current);
                grid.Rows[row].Cells[3].ToolTipText = Notes(data, new List<LootSlot>(chest.Slots).ConvertAll(s => s.Class));
                grid.Rows[row].Cells[4].ToolTipText = Notes(data, kinds);
                if (old == current) continue;
                changed++;
                grid.Rows[row].Cells[4].Style.BackColor = Color.LightYellow;
            }
            ScrollTo(grid, top);
            state.Text = changed == 0 ? "Original loot." : changed + " of " + grid.Rows.Count + " places changed.";
        }

        // The game's description of each item
        private static string Notes(GameData data, List<string> kinds)
        {
            var lines = new List<string>();
            foreach (string kind in kinds)
            {
                string text = data.Texts.Of(data.Class(kind)), line = AllyFeature.ItemName(kind.Substring(3, kind.Length - 5)) + ": " + text;
                if (text != "" && !lines.Contains(line)) lines.Add(line);
            }
            return string.Join("\n", lines.ToArray());
        }

        public override void Store(Profile profile)
        {
            foreach (var p in choices) profile.Loot[p.Key] = p.Value;
            foreach (var p in extras) profile.ExtraLoot[p.Key] = p.Value;
            foreach (var p in more) profile.MoreLoot[p.Key] = p.Value;
        }
    }
}
