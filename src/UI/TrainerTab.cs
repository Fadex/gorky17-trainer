using System;
using System.Windows.Forms;

namespace Gorky17Trainer
{
    // Base class for a page of settings. MainForm shows one per feature group.
    internal abstract class TrainerTab : TabPage
    {
        // Asks the main window to change the settings of all tabs.
        public event Action<Action<Profile>> Edit;

        // All settings as they are now, also those of the other tabs
        public Func<Profile> Current;

        protected TrainerTab(string title) : base(title)
        {
            Later.Hold(this);
            UseVisualStyleBackColor = true;
            Padding = new Padding(8);
            Font = Zoom.Font(9f);       // from the start, or everything is measured again when the page gets its window
        }

        protected void Change(Action<Profile> change)
        {
            if (Edit != null) Edit(change);
        }

        // The same pair for a part of the settings wherever it is shown.
        protected Control Buttons(Action<Profile, Random> randomise, Action<Profile> clear)
        {
            var bar = Later.Hold(new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = Padding.Empty });
            var roll = new Button { Text = "Randomise", AutoSize = true };
            roll.Click += (s, e) => Change(p => randomise(p, new Random()));
            var back = new Button { Text = "Original", AutoSize = true };
            back.Click += (s, e) => Change(clear);
            bar.Controls.Add(roll);
            bar.Controls.Add(back);
            return bar;
        }

        // Scrolls a grid that was filled again back to where it was.
        protected static void ScrollTo(DataGridView grid, int row)
        {
            if (grid.Visible) TryScroll(grid, row);
        }

        // The place in a table, for the same one built anew. A table on a page that was not shown yet has no room to scroll in,
        // so it remembers the place until it has.
        protected static void ScrollLike(DataGridView grid, DataGridView old)
        {
            object waiting = old.Tag;
            int row = waiting is int ? (int)waiting : old.FirstDisplayedScrollingRowIndex;
            if (row <= 0) return;
            grid.Tag = row;
            grid.VisibleChanged += (s, e) =>
            {
                if (grid.Tag is int && grid.Visible && grid.IsHandleCreated) grid.BeginInvoke((Action)(() =>
                {
                    if (grid.Tag is int && TryScroll(grid, (int)grid.Tag)) grid.Tag = null;
                }));
            };
        }

        private static bool TryScroll(DataGridView grid, int row)
        {
            if (row <= 0 || row >= grid.Rows.Count) return true;
            if (!grid.Visible) return false;
            try { grid.FirstDisplayedScrollingRowIndex = row; }
            catch (InvalidOperationException) { return false; }     // the window is too small for a single row
            return true;
        }

        // Show the game's original values together with the player's current choices.
        public abstract void LoadData(GameData data, Profile profile);

        // Take over what is not a setting, such as the place in a table, from the same tab in another size.
        public virtual void LookLike(TrainerTab old) { }

        // Write the current choices into the profile.
        public abstract void Store(Profile profile);
    }
}
