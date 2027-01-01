using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace Gorky17Trainer
{
    // How good one hero is with each weapon at the start.
    internal sealed class SkillsWindow : Form
    {
        private readonly List<ItemType> weapons;
        private readonly Func<ItemType, Bitmap> picture;
        private readonly Bitmap texture;
        private readonly Dictionary<string, int> original;
        private readonly ItemTiles tiles = new ItemTiles(true) { Dock = DockStyle.Fill, Least = 1 };

        public readonly Dictionary<string, int> Levels;     // by ItemType.Skill

        public SkillsWindow(string hero, List<ItemType> weapons, Func<ItemType, Bitmap> picture, Bitmap texture,
            Dictionary<string, int> original, Dictionary<string, int> levels, Func<ItemType, string> note)
        {
            this.weapons = weapons;
            this.picture = picture;
            this.texture = texture;
            this.original = original;
            Levels = levels;
            tiles.Note = note;

            const int Columns = 6;
            int gap = tiles.TileHeight / 9;
            Text = "Weapon skills: " + hero;
            Font = Zoom.Font(9f);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = MinimizeBox = ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            Padding = new Padding(gap);

            var about = new Label
            {
                Text = "Level 1 does about 55% of a weapon's damage, level 10 all of it. Skills still grow with use.",
                AutoSize = true, Dock = DockStyle.Top, Padding = new Padding(0, 0, 0, gap)
            };
            var buttons = new FlowLayoutPanel { Dock = DockStyle.Bottom, AutoSize = true, FlowDirection = FlowDirection.RightToLeft, Padding = new Padding(0, gap, 0, 0) };
            var cancel = new Button { Text = "Cancel", AutoSize = true, DialogResult = DialogResult.Cancel };
            var ok = new Button { Text = "OK", AutoSize = true, DialogResult = DialogResult.OK };
            var reset = new Button { Text = "Original", AutoSize = true };
            ok.Click += (s, e) => tiles.EndEdit(true);
            reset.Click += (s, e) =>
            {
                foreach (var p in original) Levels[p.Key] = p.Value;
                ShowLevels();
            };
            buttons.Controls.AddRange(new Control[] { cancel, ok, reset });
            AcceptButton = ok;
            CancelButton = cancel;

            tiles.Step += (weapon, steps) => Set(weapon, Levels[weapon.Skill] + steps);
            tiles.CountTyped += Set;

            Controls.Add(tiles);
            Controls.Add(about);
            Controls.Add(buttons);
            int rows = (weapons.Count + Columns - 1) / Columns;
            ClientSize = new Size(Columns * tiles.TileHeight + 2 * gap,
                rows * tiles.TileHeight + 2 * gap + about.PreferredSize.Height + buttons.PreferredSize.Height);
            ShowLevels();
            Theme.Use(this);
            foreach (Control c in Controls) Theme.Fill(c);
        }

        private void Set(ItemType weapon, int level)
        {
            Levels[weapon.Skill] = Math.Max(1, Math.Min(AllyFeature.TopSkill, level));
            ShowLevels();
        }

        private void ShowLevels()
        {
            tiles.Clear(texture);
            foreach (ItemType weapon in weapons) tiles.Add(weapon, picture(weapon), Levels[weapon.Skill], AllyFeature.TopSkill);
            tiles.Ready();
        }
    }
}
