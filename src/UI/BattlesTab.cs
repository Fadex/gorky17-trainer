using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace Gorky17Trainer
{
    // Battles in story order.
    internal sealed class BattlesTab : TrainerTab
    {
        private const int NewColumn = 2;

        private readonly DataGridView grid = new DataGridView();
        private readonly CheckBox show = new CheckBox();
        private readonly Label state = new Label();

        private Sprites pictures;       // null if the user's copy of the game has none
        private bool fitting;
        private Profile current = new Profile();     // only its battle settings are used

        // Randomises with the options of the first tab.
        public BattlesTab(SetupTab setup) : base("Battles")
        {
            var bar = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, WrapContents = true };
            show.Text = "Show new monsters (spoilers)";
            show.AutoSize = true;
            show.CheckedChanged += (s, e) => { grid.Columns[NewColumn].Visible = show.Checked; };
            state.AutoSize = true;
            state.Margin = new Padding(12, 7, 3, 3);
            show.Margin = new Padding(12, 6, 3, 3);
            bar.Controls.AddRange(new Control[] { Buttons(setup.RollMonsters, BattleRandomizer.Clear), show, state });

            grid.Dock = DockStyle.Fill;
            grid.ReadOnly = true;
            grid.AllowUserToAddRows = grid.AllowUserToDeleteRows = grid.AllowUserToResizeRows = false;
            grid.RowHeadersVisible = false;
            grid.BackgroundColor = SystemColors.Window;
            grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            grid.AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.AllCells;
            grid.DefaultCellStyle.WrapMode = DataGridViewTriState.True;
            Column("Battle", 110);
            Column("Original monsters", 200);
            Column("New monsters", 240);
            grid.Columns[NewColumn].Visible = false;
            grid.CellPainting += PaintMonsters;
            grid.ColumnWidthChanged += (s, e) => FitRowsSoon();

            Controls.Add(grid);
            Controls.Add(bar);
        }

        private void Column(string header, int weight)
        {
            grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = header, FillWeight = weight, SortMode = DataGridViewColumnSortMode.NotSortable });
        }

        public override void LoadData(GameData data, Profile profile)
        {
            current = new Profile();
            Copy(profile, current);

            pictures = Bestiary.Picture(data.Pictures, "hound", MonsterStrip.Room) == null ? null : data.Pictures;
            grid.AutoSizeRowsMode = pictures == null ? DataGridViewAutoSizeRowsMode.AllCells : DataGridViewAutoSizeRowsMode.None;

            int top = grid.FirstDisplayedScrollingRowIndex;
            grid.Rows.Clear();
            int changed = 0, open = 0, joined = 0;
            foreach (Battle b in Battle.All(data, BattleFeature.Monsters(data)))
            {
                var before = new List<MonsterStrip.Kind>();
                var after = new List<MonsterStrip.Kind>();
                foreach (Fighter f in b.Enemies)
                {
                    string wanted;
                    int turn;
                    if (f.Monster == null || !current.Monsters.TryGetValue(Profile.Key(b.Level, f.Id), out wanted)) wanted = f.Class;
                    if (!current.Arrivals.TryGetValue(Profile.Key(b.Level, f.Id), out turn)) turn = f.Turn;
                    MonsterStrip.Add(before, f.Class, f.Later, f.Turn);
                    MonsterStrip.Add(after, wanted, f.Later, turn);
                }
                var extras = new List<MonsterStrip.Kind>();
                foreach (Reinforcement r in current.Reinforcements)
                    if (r.Level.Equals(b.Level, StringComparison.OrdinalIgnoreCase)) MonsterStrip.Add(b.Story == null ? after : extras, r.Monster, true, r.Turn);

                string old = MonsterStrip.Text(before), now = MonsterStrip.Text(after), joiners = MonsterStrip.Text(extras);
                string story = b.Story == null ? "" : "Unchanged (" + b.Story + ")" + (extras.Count == 0 ? "" : ", joined by");
                int row = grid.Rows.Add(b.Where, old, b.Story == null ? now : joiners == "" ? story : story + " " + joiners);
                grid.Rows[row].Cells[1].Tag = new MonsterStrip(before, "");
                grid.Rows[row].Cells[NewColumn].Tag = new MonsterStrip(b.Story == null ? after : extras, story);
                if (pictures != null)
                    foreach (int c in new[] { 1, NewColumn }) grid.Rows[row].Cells[c].ToolTipText = ItemNotes.Wrap((string)grid.Rows[row].Cells[c].Value);
                if (b.Story == null) open++;
                if (old == now && extras.Count == 0) continue;
                if (b.Story == null) changed++;
                else joined++;
                grid.Rows[row].Cells[NewColumn].Style.BackColor = Color.LightYellow;
            }
            if (grid.IsHandleCreated) FitRowsSoon();
            ScrollTo(grid, top);
            state.Text = changed + joined == 0 ? "Original monsters." : changed + " of " + open + " battles changed"
                + (joined == 0 ? "." : ", " + joined + " boss or soldier fights get reinforcements.");
        }

        // The grid allows no new row heights while it is still setting the width of its columns.
        private void FitRowsSoon()
        {
            if (fitting || pictures == null || !grid.IsHandleCreated) return;
            fitting = true;
            grid.BeginInvoke((Action)(() =>
            {
                fitting = false;
                FitRows();
            }));
        }

        // Tall enough for the pictures
        private void FitRows()
        {
            if (pictures == null) return;
            foreach (DataGridViewRow row in grid.Rows)
            {
                int height = TextRenderer.MeasureText((string)row.Cells[0].Value, grid.Font,
                    new Size(Math.Max(1, grid.Columns[0].Width - 8), 0), TextFormatFlags.WordBreak).Height + 6;
                for (int c = 1; c <= NewColumn; c++)
                    if (grid.Columns[c].Visible) height = Math.Max(height, ((MonsterStrip)row.Cells[c].Tag).Height(grid.Columns[c].Width, grid.Font));
                if (row.Height != height) row.Height = height;
            }
            grid.ClearSelection();
        }

        private void PaintMonsters(object sender, DataGridViewCellPaintingEventArgs e)
        {
            if (pictures == null || e.RowIndex < 0 || e.ColumnIndex < 1) return;
            e.Paint(e.CellBounds, DataGridViewPaintParts.All & ~DataGridViewPaintParts.ContentForeground);
            bool selected = (e.State & DataGridViewElementStates.Selected) != 0;
            ((MonsterStrip)grid.Rows[e.RowIndex].Cells[e.ColumnIndex].Tag).Paint(e.Graphics, e.CellBounds, pictures, grid.Font,
                selected ? e.CellStyle.SelectionForeColor : e.CellStyle.ForeColor);
            e.Handled = true;
        }

        public override void Store(Profile profile)
        {
            Copy(current, profile);
        }

        private static void Copy(Profile from, Profile to)
        {
            foreach (var p in from.Monsters) to.Monsters[p.Key] = p.Value;
            foreach (var p in from.Arrivals) to.Arrivals[p.Key] = p.Value;
            to.Reinforcements.AddRange(from.Reinforcements);
        }
    }
}
