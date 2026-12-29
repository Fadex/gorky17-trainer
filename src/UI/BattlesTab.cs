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

            int top = grid.FirstDisplayedScrollingRowIndex;
            grid.Rows.Clear();
            int changed = 0, open = 0, joined = 0;
            foreach (Battle b in Battle.All(data, BattleFeature.Monsters(data)))
            {
                var before = new List<string>();
                var after = new List<string>();
                foreach (Fighter f in b.Enemies)
                {
                    string wanted;
                    int turn;
                    if (f.Monster == null || !current.Monsters.TryGetValue(Profile.Key(b.Level, f.Id), out wanted)) wanted = f.Class;
                    if (!current.Arrivals.TryGetValue(Profile.Key(b.Level, f.Id), out turn)) turn = f.Turn;
                    before.Add(Describe(f.Class, f.Later, f.Turn));
                    after.Add(Describe(wanted, f.Later, turn));
                }
                var extras = new List<string>();
                foreach (Reinforcement r in current.Reinforcements)
                    if (r.Level.Equals(b.Level, StringComparison.OrdinalIgnoreCase)) extras.Add(Describe(r.Monster, true, r.Turn));
                after.AddRange(extras);

                string old = Group(before), now = Group(after);
                int row = grid.Rows.Add(b.Where, old, b.Story == null ? now
                    : "Unchanged (" + b.Story + ")" + (extras.Count == 0 ? "" : ", joined by " + Group(extras)));
                if (b.Story == null) open++;
                if (old == now) continue;
                if (b.Story == null) changed++;
                else joined++;
                grid.Rows[row].Cells[NewColumn].Style.BackColor = Color.LightYellow;
            }
            ScrollTo(grid, top);
            state.Text = changed + joined == 0 ? "Original monsters." : changed + " of " + open + " battles changed"
                + (joined == 0 ? "." : ", " + joined + " boss or soldier fights get reinforcements.");
        }

        private static string Describe(string cls, bool later, int turn)
        {
            string name = EnemyFeature.EnemyName("ft_" + cls + ".ss");
            return !later ? name : turn > 0 ? name + " (from turn " + turn + ")" : name + " (later)";
        }

        private static string Group(List<string> names)
        {
            var parts = new List<string>();
            foreach (string name in names)
            {
                if (names.IndexOf(name) != names.LastIndexOf(name))
                {
                    string counted = names.FindAll(n => n == name).Count + " x " + name;
                    if (!parts.Contains(counted)) parts.Add(counted);
                }
                else parts.Add(name);
            }
            return string.Join(", ", parts.ToArray());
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
