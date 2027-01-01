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

        private readonly PictureGrid grid = new PictureGrid();
        private readonly CheckBox show = new CheckBox();
        private readonly Label state = new Label();

        private Profile current = new Profile();     // only its battle settings are used

        // Randomises with the options of the first tab.
        public BattlesTab(SetupTab setup) : base("Battles")
        {
            var bar = Later.Hold(new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, WrapContents = true });
            show.Text = "Show new monsters (spoilers)";
            show.AutoSize = true;
            show.CheckedChanged += (s, e) => { grid.Columns[NewColumn].Visible = show.Checked; };
            state.AutoSize = true;
            state.Margin = new Padding(12, 7, 3, 3);
            show.Margin = new Padding(12, 6, 3, 3);
            bar.Controls.AddRange(new Control[] { Buttons(setup.RollMonsters, BattleRandomizer.Clear), show, state });

            grid.Column("Battle", 110);
            grid.Column("Original monsters", 200);
            grid.Column("New monsters", 240);
            grid.Columns[NewColumn].Visible = false;

            Controls.Add(grid);
            Controls.Add(bar);
        }

        public override void LoadData(GameData data, Profile profile)
        {
            current = new Profile();
            Copy(profile, current);

            int top = grid.FirstDisplayedScrollingRowIndex;
            bool pictures = Bestiary.Picture(data.Pictures, "hound", Room) != null;
            grid.Begin(pictures);
            int changed = 0, open = 0, joined = 0;
            foreach (Battle b in Battle.All(data, BattleFeature.Monsters(data)))
            {
                var before = new List<Kind>();
                var after = new List<Kind>();
                foreach (Fighter f in b.Enemies)
                {
                    string wanted;
                    int turn;
                    if (f.Monster == null || !current.Monsters.TryGetValue(Profile.Key(b.Level, f.Id), out wanted)) wanted = f.Class;
                    if (!current.Arrivals.TryGetValue(Profile.Key(b.Level, f.Id), out turn)) turn = f.Turn;
                    Add(before, f.Class, f.Later, f.Turn);
                    Add(after, wanted, f.Later, turn);
                }
                var extras = new List<Kind>();
                foreach (Reinforcement r in current.Reinforcements)
                    if (r.Level.Equals(b.Level, StringComparison.OrdinalIgnoreCase)) Add(b.Story == null ? after : extras, r.Monster, true, r.Turn);

                string old = Describe(before), now = Describe(after), joiners = Describe(extras);
                string story = b.Story == null ? "" : "Unchanged (" + b.Story + ")" + (extras.Count == 0 ? "" : ", joined by");
                int row = grid.Rows.Add(b.Where, old, b.Story == null ? now : joiners == "" ? story : story + " " + joiners);
                grid.SetPictures(row, 1, Strip(data, before, ""));
                grid.SetPictures(row, NewColumn, Strip(data, b.Story == null ? after : extras, story));
                if (pictures)
                    foreach (int c in new[] { 1, NewColumn }) grid.Rows[row].Cells[c].ToolTipText = ItemNotes.Wrap((string)grid.Rows[row].Cells[c].Value);
                if (b.Story == null) open++;
                if (old == now && extras.Count == 0) continue;
                if (b.Story == null) changed++;
                else joined++;
                grid.Rows[row].Cells[NewColumn].Style.BackColor = Theme.Swapped;
            }
            grid.Finish();
            ScrollTo(grid, top);
            state.Text = changed + joined == 0 ? "Original monsters." : changed + " of " + open + " battles changed"
                + (joined == 0 ? "." : ", " + joined + " boss or soldier fights get reinforcements.");
        }

        private sealed class Kind
        {
            public string Class, When;      // When: "" from the start, "turn 3" or "later"
            public int Count;
        }

        private static readonly Size Room = new Size(50, 42);

        private static PictureStrip Strip(GameData data, List<Kind> kinds, string intro)
        {
            return new PictureStrip(kinds.ConvertAll(k => new PictureStrip.Item
            {
                Name = Bestiary.Name(k.Class), Count = k.Count, Remark = k.When,
                Picture = room => Bestiary.Picture(data.Pictures, k.Class, room)
            }), intro, Room, 86);
        }

        private static void Add(List<Kind> kinds, string cls, bool later, int turn)
        {
            string when = !later ? "" : turn > 0 ? "turn " + turn : "later";
            Kind same = kinds.Find(k => k.Class.Equals(cls, StringComparison.OrdinalIgnoreCase) && k.When == when);
            if (same == null) kinds.Add(new Kind { Class = cls, When = when, Count = 1 });
            else same.Count++;
        }

        private static string Describe(List<Kind> kinds)
        {
            return string.Join(", ", kinds.ConvertAll(k => (k.Count > 1 ? k.Count + " x " : "") + Bestiary.Name(k.Class)
                + (k.When == "" ? "" : k.When == "later" ? " (later)" : " (from " + k.When + ")")).ToArray());
        }

        public override void LookLike(TrainerTab old)
        {
            var other = (BattlesTab)old;
            show.Checked = other.show.Checked;
            ScrollLike(grid, other.grid);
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
