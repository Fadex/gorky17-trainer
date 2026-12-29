using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Windows.Forms;

namespace Gorky17Trainer
{
    internal sealed class AlliesTab : TrainerTab
    {
        private readonly ListBox list = new ListBox();
        private readonly Label note = new Label();
        private readonly NumericUpDown[] stats = new NumericUpDown[AllyFeature.StatList.Length];
        private readonly Label[] originals = new Label[AllyFeature.StatList.Length];
        private readonly Label[] names = new Label[AllyFeature.StatList.Length];
        private readonly DataGridView inventory = new DataGridView();

        private List<Ally> allies = new List<Ally>();
        private List<ItemType> items = new List<ItemType>();
        private Profile edits = new Profile();     // only the Stats and Items dictionaries are used
        private bool loading;

        public AlliesTab() : base("Allies")
        {
            list.Dock = DockStyle.Left;
            list.Width = 150;
            list.IntegralHeight = false;
            list.SelectedIndexChanged += (s, e) => ShowAlly();

            var statPanel = new TableLayoutPanel { Dock = DockStyle.Left, AutoSize = true, ColumnCount = 3, Padding = new Padding(8, 0, 8, 0) };
            statPanel.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            statPanel.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            statPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 80));     // same width for every ally
            var title = new Label { Text = "Statistics", AutoSize = true, Font = new Font("Segoe UI", 9f, FontStyle.Bold) };
            statPanel.Controls.Add(title, 0, 0);
            statPanel.SetColumnSpan(title, 3);
            for (int i = 0; i < stats.Length; i++)
            {
                StatInfo info = AllyFeature.StatList[i];
                stats[i] = new NumericUpDown { Minimum = 0, Maximum = 9999, Width = 70 };
                originals[i] = new Label { AutoSize = true, Anchor = AnchorStyles.Left, ForeColor = SystemColors.GrayText };
                int index = i;
                stats[i].ValueChanged += (s, e) => StatChanged(index);
                names[i] = new Label { Text = info.Label, AutoSize = true, Anchor = AnchorStyles.Left };
                statPanel.Controls.Add(names[i], 0, i + 1);
                statPanel.Controls.Add(stats[i], 1, i + 1);
                statPanel.Controls.Add(originals[i], 2, i + 1);
            }
            var reset = new Button { Text = "Reset this ally", AutoSize = true };
            reset.Click += (s, e) => ResetAlly();
            statPanel.Controls.Add(reset, 0, stats.Length + 1);
            statPanel.SetColumnSpan(reset, 3);
            note.AutoSize = true;
            note.MaximumSize = new Size(270, 0);
            statPanel.Controls.Add(note, 0, stats.Length + 2);
            statPanel.SetColumnSpan(note, 3);

            inventory.Dock = DockStyle.Fill;
            inventory.AllowUserToAddRows = inventory.AllowUserToDeleteRows = inventory.AllowUserToResizeRows = false;
            inventory.RowHeadersVisible = false;
            inventory.BackgroundColor = SystemColors.Window;
            inventory.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            inventory.EditMode = DataGridViewEditMode.EditOnEnter;
            Column("Starting item", 160, true);
            Column("Type", 70, true);
            Column("Original", 60, true);
            Column("Quantity", 70, false);
            inventory.CellValidating += ValidateQuantity;
            inventory.CellEndEdit += (s, e) => ItemChanged(e.RowIndex);

            // docking order: last added is docked first
            Controls.Add(inventory);
            Controls.Add(statPanel);
            Controls.Add(list);
        }

        private void Column(string header, int weight, bool readOnly)
        {
            var c = new DataGridViewTextBoxColumn
            {
                HeaderText = header,
                FillWeight = weight,
                ReadOnly = readOnly,
                SortMode = DataGridViewColumnSortMode.NotSortable
            };
            if (readOnly) c.DefaultCellStyle.BackColor = SystemColors.Control;
            inventory.Columns.Add(c);
        }

        private Ally Selected
        {
            get { return list.SelectedIndex < 0 ? null : allies[list.SelectedIndex]; }
        }

        public override void LoadData(GameData data, Profile profile)
        {
            edits = new Profile();
            allies = AllyFeature.Allies(data);
            // Older profiles may hold settings for characters no longer listed.
            foreach (var p in profile.Stats)
                if (allies.Exists(a => a.Stats.ContainsKey(p.Key.Split('|')[1]) && Owns(a, p.Key))) edits.Stats[p.Key] = p.Value;
            foreach (var p in profile.Items)
                if (allies.Exists(a => Owns(a, p.Key))) edits.Items[p.Key] = p.Value;
            items = AllyFeature.Catalogue(data);

            list.Items.Clear();
            foreach (Ally a in allies) list.Items.Add(a.Name);
            if (allies.Count > 0) list.SelectedIndex = 0;
        }

        private static bool Owns(Ally ally, string key)
        {
            return key.Split('|')[0].Equals(ally.Id, StringComparison.OrdinalIgnoreCase);
        }

        public override void Store(Profile profile)
        {
            inventory.EndEdit();
            foreach (var p in edits.Stats) profile.Stats[p.Key] = p.Value;
            foreach (var p in edits.Items) profile.Items[p.Key] = p.Value;
        }

        private void ShowAlly()
        {
            Ally ally = Selected;
            if (ally == null) return;
            loading = true;
            for (int i = 0; i < stats.Length; i++)
            {
                StatInfo info = AllyFeature.StatList[i];
                int original, value;
                bool has = ally.Stats.TryGetValue(info.Key, out original);
                if (!edits.Stats.TryGetValue(Profile.Key(ally.Id, info.Key), out value)) value = original;
                // widen the limits if the game itself goes beyond them
                stats[i].Minimum = 0;
                stats[i].Maximum = Math.Max(info.Max, Math.Max(original, value));
                stats[i].Value = Math.Max(0, value);
                stats[i].Minimum = has ? Math.Min(info.Min, original) : 0;
                stats[i].Enabled = has;
                names[i].Visible = stats[i].Visible = originals[i].Visible = has;
                originals[i].Text = "was " + original;
            }

            inventory.Rows.Clear();
            inventory.Visible = ally.HasInventory;
            if (ally.HasInventory)
                foreach (ItemType item in OwnedFirst(ally))
                {
                    int original, value;
                    ally.Items.TryGetValue(item.Class, out original);
                    if (!edits.Items.TryGetValue(Profile.Key(ally.Id, item.Class), out value)) value = original;
                    int row = inventory.Rows.Add(item.Name, item.Category, original, value);
                    inventory.Rows[row].Tag = item;
                }
            note.Text = ally.Starter ? "Needs a new game." : "Apply before they first appear.";
            loading = false;
        }

        private List<ItemType> OwnedFirst(Ally ally)
        {
            Predicate<ItemType> owned = item =>
                (item.Obtainable && ally.Items.ContainsKey(item.Class)) || edits.Items.ContainsKey(Profile.Key(ally.Id, item.Class));
            var sorted = items.FindAll(owned);
            sorted.AddRange(items.FindAll(item => item.Obtainable && !owned(item)));
            return sorted;
        }

        private void StatChanged(int i)
        {
            Ally ally = Selected;
            if (loading || ally == null || !stats[i].Enabled) return;
            string key = AllyFeature.StatList[i].Key;
            Record(edits.Stats, Profile.Key(ally.Id, key), (int)stats[i].Value, ally.Stats[key]);
        }

        private void ValidateQuantity(object sender, DataGridViewCellValidatingEventArgs e)
        {
            if (e.ColumnIndex != 3 || loading) return;
            var item = (ItemType)inventory.Rows[e.RowIndex].Tag;
            if (item == null) return;
            // a weapon already owned more than once stays allowed
            int max = Math.Max(item.Max, Convert.ToInt32(inventory.Rows[e.RowIndex].Cells[2].Value, CultureInfo.InvariantCulture));
            int value;
            if (!int.TryParse(Convert.ToString(e.FormattedValue), out value) || value < 0 || value > max)
            {
                e.Cancel = true;
                note.Text = item.Name + ": enter a number from 0 to " + max + " (Esc to undo).";
            }
        }

        private void ItemChanged(int row)
        {
            Ally ally = Selected;
            if (loading || ally == null || row < 0) return;
            var item = (ItemType)inventory.Rows[row].Tag;
            int value = Convert.ToInt32(inventory.Rows[row].Cells[3].Value, CultureInfo.InvariantCulture);
            int original;
            ally.Items.TryGetValue(item.Class, out original);
            Record(edits.Items, Profile.Key(ally.Id, item.Class), value, original);
        }

        private static void Record(Dictionary<string, int> target, string key, int value, int original)
        {
            if (value == original) target.Remove(key);
            else target[key] = value;
        }

        private void ResetAlly()
        {
            Ally ally = Selected;
            if (ally == null) return;
            inventory.CancelEdit();
            foreach (StatInfo info in AllyFeature.StatList) edits.Stats.Remove(Profile.Key(ally.Id, info.Key));
            foreach (ItemType item in items) edits.Items.Remove(Profile.Key(ally.Id, item.Class));
            ShowAlly();
        }
    }
}
