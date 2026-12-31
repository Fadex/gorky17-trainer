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
            UseVisualStyleBackColor = true;
            Padding = new Padding(8);
        }

        protected void Change(Action<Profile> change)
        {
            if (Edit != null) Edit(change);
        }

        // The same pair for a part of the settings wherever it is shown.
        protected Control Buttons(Action<Profile, Random> randomise, Action<Profile> clear)
        {
            var bar = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = Padding.Empty };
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
            if (grid.Visible && row > 0 && row < grid.Rows.Count) grid.FirstDisplayedScrollingRowIndex = row;
        }

        // Show the game's original values together with the player's current choices.
        public abstract void LoadData(GameData data, Profile profile);

        // Write the current choices into the profile.
        public abstract void Store(Profile profile);
    }
}
