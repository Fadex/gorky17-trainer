using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Windows.Forms;

namespace Gorky17Trainer
{
    internal enum CellKind { Original, Number, Flag, Choice }

    internal sealed class GridColumn
    {
        public string Key, Header;
        public CellKind Kind = CellKind.Number;
        public string[] Choices;            // for Choice: value = position in this list
        public Func<int, int> Baseline;     // value used without an override (default: the original)
        public bool CanAdd = true;          // editable even if the script does not set it
        public int Width = 70;
        public int Min = 0, Max = 9999;
    }

    // One row per enemy/attack/weapon, one column per value. Edited cells are stored as
    // overrides and highlighted; emptying a number cell goes back to the default.
    internal sealed class OverrideGrid : DataGridView
    {
        private static readonly Color Changed = Color.FromArgb(255, 236, 170);

        private List<Entity> entities = new List<Entity>();
        private GridColumn[] columns;
        private readonly Dictionary<string, int> overrides = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        private bool filling;

        public OverrideGrid(params GridColumn[] definitions)
        {
            columns = definitions;
            Dock = DockStyle.Fill;
            AllowUserToAddRows = AllowUserToDeleteRows = AllowUserToResizeRows = false;
            RowHeadersVisible = false;
            BackgroundColor = SystemColors.Window;
            EditMode = DataGridViewEditMode.EditOnEnter;
            SelectionMode = DataGridViewSelectionMode.CellSelect;
            ColumnHeadersDefaultCellStyle.WrapMode = DataGridViewTriState.True;
            ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize;

            Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Name", Width = 140, ReadOnly = true, Frozen = true });
            foreach (GridColumn c in columns)
            {
                DataGridViewColumn column;
                if (c.Kind == CellKind.Flag) column = new DataGridViewCheckBoxColumn();
                else if (c.Kind == CellKind.Choice)
                {
                    var combo = new DataGridViewComboBoxColumn { FlatStyle = FlatStyle.Flat };
                    combo.Items.AddRange(c.Choices);
                    column = combo;
                }
                else column = new DataGridViewTextBoxColumn();
                column.HeaderText = c.Header;
                column.Width = c.Width;
                column.ReadOnly = c.Kind == CellKind.Original;
                Columns.Add(column);
            }
            foreach (DataGridViewColumn column in Columns) column.SortMode = DataGridViewColumnSortMode.NotSortable;
        }

        public void Load(List<Entity> rows, Dictionary<string, int> saved)
        {
            CancelEdit();
            entities = rows;
            overrides.Clear();
            foreach (Entity e in rows)
                foreach (GridColumn c in columns)
                {
                    int value;
                    string key = Profile.Key(e.File, c.Key);
                    if (c.Kind != CellKind.Original && saved.TryGetValue(key, out value)) overrides[key] = value;
                }
            CurrentCell = null;
            Rows.Clear();
            foreach (Entity e in rows) Rows.Add();
            Fill();
        }

        public void Store(Dictionary<string, int> target)
        {
            EndEdit();
            foreach (var p in overrides) target[p.Key] = p.Value;
        }

        // Redraws all cells, e.g. after the percentage slider moved.
        public void Fill()
        {
            filling = true;
            for (int r = 0; r < entities.Count; r++)
            {
                Rows[r].Cells[0].Value = entities[r].Name;
                Rows[r].Cells[0].Style.BackColor = SystemColors.Control;
                for (int c = 0; c < columns.Length; c++) FillCell(r, c);
            }
            filling = false;
        }

        private void FillCell(int row, int index)
        {
            Entity e = entities[row];
            GridColumn c = columns[index];
            DataGridViewCell cell = Rows[row].Cells[index + 1];
            int original, value;
            bool defined = e.Values.TryGetValue(c.Key, out original);

            if (!defined && !c.CanAdd)
            {
                cell.Value = null;
                cell.ReadOnly = true;
                cell.Style.BackColor = SystemColors.ControlDark;
                return;
            }
            bool overridden = overrides.TryGetValue(Profile.Key(e.File, c.Key), out value);
            if (!overridden) value = c.Baseline == null ? original : c.Baseline(original);

            if (c.Kind == CellKind.Flag) cell.Value = value != 0;
            else if (c.Kind == CellKind.Choice)
            {
                var combo = (DataGridViewComboBoxCell)cell;
                string text = value >= 0 && value < c.Choices.Length ? c.Choices[value] : value.ToString(CultureInfo.InvariantCulture);
                if (!combo.Items.Contains(text)) combo.Items.Add(text);
                cell.Value = text;
            }
            else cell.Value = value.ToString(CultureInfo.InvariantCulture);

            if (c.Kind == CellKind.Original) cell.Style.BackColor = SystemColors.Control;
            else
            {
                cell.Style.BackColor = overridden ? Changed : SystemColors.Window;
                cell.ToolTipText = "Original: " + (c.Kind == CellKind.Flag ? (original != 0 ? "yes" : "no")
                    : c.Kind == CellKind.Choice && original < c.Choices.Length ? c.Choices[original] : original.ToString());
            }
        }

        private void Record(int row, int column)
        {
            if (filling || row < 0 || column < 1) return;
            Entity e = entities[row];
            GridColumn c = columns[column - 1];
            if (c.Kind == CellKind.Original || Rows[row].Cells[column].ReadOnly) return;

            int original;
            e.Values.TryGetValue(c.Key, out original);
            int baseline = c.Baseline == null ? original : c.Baseline(original);
            string key = Profile.Key(e.File, c.Key);
            object cell = Rows[row].Cells[column].Value;

            int value = baseline;
            if (c.Kind == CellKind.Flag) value = Convert.ToBoolean(cell) ? 1 : 0;
            else if (c.Kind == CellKind.Choice)
            {
                int i = Array.IndexOf(c.Choices, Convert.ToString(cell));
                if (i >= 0) value = i;
            }
            else
            {
                int typed;
                if (int.TryParse(Convert.ToString(cell), out typed)) value = typed;
            }

            if (value == baseline) overrides.Remove(key);
            else overrides[key] = value;
            filling = true;
            FillCell(row, column - 1);
            filling = false;
        }

        protected override void OnCellValidating(DataGridViewCellValidatingEventArgs e)
        {
            base.OnCellValidating(e);
            if (filling || e.ColumnIndex < 1 || e.RowIndex < 0) return;
            GridColumn c = columns[e.ColumnIndex - 1];
            if (c.Kind != CellKind.Number || Rows[e.RowIndex].Cells[e.ColumnIndex].ReadOnly) return;
            string text = Convert.ToString(e.FormattedValue).Trim();
            if (text.Length == 0) return;   // back to default
            int value, original;
            entities[e.RowIndex].Values.TryGetValue(c.Key, out original);
            if (!int.TryParse(text, out value) || value < Math.Min(c.Min, original) || value > Math.Max(c.Max, original))
            {
                e.Cancel = true;
                MessageBox.Show(FindForm(), "Enter a number from " + c.Min + " to " + c.Max + ", or leave empty for the default.", c.Header);
            }
        }

        protected override void OnCellEndEdit(DataGridViewCellEventArgs e)
        {
            base.OnCellEndEdit(e);
            Record(e.RowIndex, e.ColumnIndex);
        }

        // check boxes and drop-downs take effect immediately
        protected override void OnCurrentCellDirtyStateChanged(EventArgs e)
        {
            base.OnCurrentCellDirtyStateChanged(e);
            if (IsCurrentCellDirty && (CurrentCell is DataGridViewCheckBoxCell || CurrentCell is DataGridViewComboBoxCell))
            {
                CommitEdit(DataGridViewDataErrorContexts.Commit);
                Record(CurrentCell.RowIndex, CurrentCell.ColumnIndex);
            }
        }

        // The same as typing a value.
        public void SetValue(string file, string key, int value)
        {
            int row = entities.FindIndex(e => e.File.Equals(file, StringComparison.OrdinalIgnoreCase)), column = Array.FindIndex(columns, c => c.Key == key);
            if (row < 0 || column < 0) return;
            int original;
            entities[row].Values.TryGetValue(key, out original);
            if (value == original) overrides.Remove(Profile.Key(entities[row].File, key));
            else overrides[Profile.Key(entities[row].File, key)] = value;
            filling = true;
            FillCell(row, column);
            filling = false;
        }

        public void ResetSelected()
        {
            var rows = new HashSet<int>();
            foreach (DataGridViewCell cell in SelectedCells) rows.Add(cell.RowIndex);
            CancelEdit();
            CurrentCell = null;
            foreach (int r in rows)
                foreach (GridColumn c in columns) overrides.Remove(Profile.Key(entities[r].File, c.Key));
            Fill();
        }

        public void ResetAll()
        {
            CancelEdit();
            CurrentCell = null;
            overrides.Clear();
            Fill();
        }

        // Puts reset buttons under the grid.
        public Control WithToolbar(string hint)
        {
            var panel = new Panel { Dock = DockStyle.Fill };
            var bar = new FlowLayoutPanel { Dock = DockStyle.Bottom, AutoSize = true, WrapContents = false };
            var selected = new Button { Text = "Reset selected", AutoSize = true };
            selected.Click += (s, e) => ResetSelected();
            var all = new Button { Text = "Reset all", AutoSize = true };
            all.Click += (s, e) => ResetAll();
            bar.Controls.Add(selected);
            bar.Controls.Add(all);
            bar.Controls.Add(new Label { Text = hint, AutoSize = true, Margin = new Padding(8, 8, 0, 0), ForeColor = SystemColors.GrayText });
            panel.Controls.Add(this);
            panel.Controls.Add(bar);
            return panel;
        }
    }
}
