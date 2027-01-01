using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace Gorky17Trainer
{
    // Items as pictures on the background of the game's inventory. A bag also shows how many of each there are, with
    // buttons for one more or less; a shelf only offers its items.
    internal sealed class ItemTiles : Panel
    {
        private sealed class Tile
        {
            public ItemType Item;
            public Bitmap Picture;
            public int Count, Most, Cell;
        }

        private static readonly Color Ink = Color.FromArgb(226, 220, 200), Brass = Color.FromArgb(150, 132, 88), Dark = Color.FromArgb(44, 46, 48);

        private readonly bool bag;
        private readonly List<Tile> tiles = new List<Tile>();
        private readonly ToolTip tips = new ToolTip { AutoPopDelay = 30000 };
        private readonly NumericUpDown editor = new NumericUpDown { Visible = false, TextAlign = HorizontalAlignment.Center };
        private readonly Font small = Zoom.Font(8f), bold = Zoom.Font(9f, FontStyle.Bold);
        private readonly float scale;
        private Bitmap background;
        private int hover = -1, focused, editing = -1;

        public string EmptyText = "";
        public int Least;           // of each item in a bag
        public bool Grouped;        // a group of items begins on a new row unless the rest of this one has room for it

        // How many more (or fewer, if negative) of an item are wanted, in steps
        public event Action<ItemType, int> Step;
        public event Action<ItemType, int> CountTyped;

        // The text for the mouse over an item
        public Func<ItemType, string> Note = item => "";

        public ItemTiles(bool bag)
        {
            this.bag = bag;
            scale = Zoom.Scale();
            DoubleBuffered = true;
            ResizeRedraw = true;
            AutoScroll = true;
            TabStop = true;
            BackColor = Dark;
            SetStyle(ControlStyles.Selectable, true);
            Controls.Add(editor);
            editor.Leave += (s, e) => EndEdit(true);
            editor.KeyDown += (s, e) =>
            {
                if (e.KeyCode != Keys.Enter && e.KeyCode != Keys.Escape) return;
                e.SuppressKeyPress = true;
                EndEdit(e.KeyCode == Keys.Enter);
                Focus();
            };
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                tips.Dispose();
                small.Dispose();
                ready.Dispose();
                bold.Dispose();
            }
            base.Dispose(disposing);
        }

        private int Px(int n) { return (int)Math.Round(n * scale); }

        public int TileHeight { get { return Px(bag ? 92 : 72); } }

        public void Clear(Bitmap texture)
        {
            EndEdit(false);
            background = texture;
            tiles.Clear();
            hover = -1;
            tips.SetToolTip(this, null);
        }

        public void Add(ItemType item, Bitmap picture, int count, int most)
        {
            tiles.Add(new Tile { Item = item, Picture = picture, Count = count, Most = most });
        }

        // After the last Add
        public void Ready()
        {
            focused = Math.Max(0, Math.Min(focused, tiles.Count - 1));
            Arrange();
            Invalidate();
        }

        private int Columns { get { return Math.Max(1, ClientSize.Width / Px(82)); } }

        private void Arrange()
        {
            int cell = 0;
            for (int i = 0; i < tiles.Count; i++)
            {
                if (Grouped && StartsGroup(i))
                {
                    int size = 1, column = cell % Columns;
                    while (i + size < tiles.Count && !StartsGroup(i + size)) size++;
                    if (column + size > Columns) cell += (Columns - column) % Columns;
                }
                tiles[i].Cell = cell++;
            }
            AutoScrollMinSize = new Size(0, (cell + Columns - 1) / Columns * TileHeight);
        }

        private bool StartsGroup(int i) { return i > 0 && tiles[i].Item.Group != tiles[i - 1].Item.Group; }

        protected override void OnResize(EventArgs e)
        {
            EndEdit(true);
            Arrange();
            base.OnResize(e);
        }

        protected override void OnScroll(ScrollEventArgs e)
        {
            EndEdit(true);
            base.OnScroll(e);
            Invalidate();       // the background does not move along
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            EndEdit(true);
            base.OnMouseWheel(e);
            Invalidate();
        }

        // The editor would otherwise be scrolled to when it gets the focus.
        protected override Point ScrollToControl(Control active) { return DisplayRectangle.Location; }

        private Rectangle Place(int i)
        {
            int width = ClientSize.Width / Columns;
            int cell = tiles[i].Cell;
            return new Rectangle(cell % Columns * width, cell / Columns * TileHeight + AutoScrollPosition.Y, width, TileHeight);
        }

        private int At(Point p)
        {
            for (int i = 0; i < tiles.Count; i++) if (Place(i).Contains(p)) return i;
            return -1;
        }

        private Rectangle Less(Rectangle r) { return new Rectangle(r.X + r.Width / 2 - Px(36), r.Bottom - Px(24), Px(20), Px(20)); }
        private Rectangle More(Rectangle r) { return new Rectangle(r.X + r.Width / 2 + Px(16), r.Bottom - Px(24), Px(20), Px(20)); }
        private Rectangle Number(Rectangle r) { return new Rectangle(r.X + r.Width / 2 - Px(16), r.Bottom - Px(24), Px(32), Px(20)); }

        private readonly Ready ready = new Ready();

        private void Repaint(int i) { if (i >= 0 && i < tiles.Count) Invalidate(Place(i)); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            ready.Wall(g, background, ClientSize, Rectangle.Intersect(e.ClipRectangle, ClientRectangle));
            const TextFormatFlags Middle = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix;
            if (tiles.Count == 0) TextRenderer.DrawText(g, EmptyText, Font, ClientRectangle, Ink, Middle | TextFormatFlags.WordBreak);

            for (int i = 0; i < tiles.Count; i++)
            {
                Tile tile = tiles[i];
                Rectangle all = Place(i), r = Rectangle.Inflate(all, -Px(2), -Px(2));
                if (!r.IntersectsWith(e.ClipRectangle)) continue;
                using (var fill = new SolidBrush(Color.FromArgb(i == hover ? 70 : bag ? 26 : 0, Color.White))) g.FillRectangle(fill, r);
                if (i == hover || bag || (Focused && i == focused))
                    using (var line = new Pen(i == hover || (Focused && i == focused) ? Ink : Brass)) g.DrawRectangle(line, r.X, r.Y, r.Width - 1, r.Height - 1);

                var room = new Rectangle(r.X + Px(4), r.Y + Px(3), r.Width - Px(8), Px(38));
                if (tile.Picture != null)
                {
                    float fit = Math.Min(Math.Min((float)room.Width / tile.Picture.Width, (float)room.Height / tile.Picture.Height), scale);
                    float w = tile.Picture.Width * fit, h = tile.Picture.Height * fit;
                    ready.Picture(g, tile.Picture, room.X + (room.Width - w) / 2, room.Y + (room.Height - h) / 2, w, h);
                }
                if (Grouped && StartsGroup(i) && tile.Cell % Columns > 0)
                    using (var line = new Pen(Brass)) g.DrawLine(line, all.X, all.Y + Px(8), all.X, all.Bottom - Px(8));
                DrawName(g, tile.Item.Name, new Rectangle(r.X, room.Bottom, r.Width, Px(26)));
                if (!bag) continue;
                TextRenderer.DrawText(g, tile.Count.ToString(), bold, Number(all), Color.White, Middle);
                DrawSign(g, Less(all), false, tile.Count > Least);
                DrawSign(g, More(all), true, tile.Count < tile.Most);
            }
        }

        // On two lines if it is too long for one
        private void DrawName(Graphics g, string name, Rectangle r)
        {
            const TextFormatFlags Line = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding | TextFormatFlags.NoClipping;
            int gap = name.LastIndexOf(' ');
            if (gap < 0 || TextRenderer.MeasureText(g, name, small, r.Size, TextFormatFlags.NoPadding).Width <= r.Width)
            {
                TextRenderer.DrawText(g, name, small, r, Ink, Line);
                return;
            }
            TextRenderer.DrawText(g, name.Substring(0, gap), small, new Rectangle(r.X, r.Y, r.Width, r.Height / 2), Ink, Line);
            TextRenderer.DrawText(g, name.Substring(gap + 1), small, new Rectangle(r.X, r.Y + r.Height / 2, r.Width, r.Height / 2), Ink, Line);
        }

        private void DrawSign(Graphics g, Rectangle r, bool plus, bool on)
        {
            using (var fill = new SolidBrush(Color.FromArgb(150, 20, 20, 20))) g.FillRectangle(fill, r);
            using (var line = new Pen(Brass)) g.DrawRectangle(line, r.X, r.Y, r.Width - 1, r.Height - 1);
            using (var pen = new Pen(on ? Ink : Color.DimGray, Math.Max(2, Px(2))))
            {
                int x = r.X + r.Width / 2, y = r.Y + r.Height / 2, arm = Px(5);
                g.DrawLine(pen, x - arm, y, x + arm, y);
                if (plus) g.DrawLine(pen, x, y - arm, x, y + arm);
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            int now = At(e.Location);
            Cursor = now >= 0 && (!bag || Less(Place(now)).Contains(e.Location) || More(Place(now)).Contains(e.Location) || Number(Place(now)).Contains(e.Location))
                ? Cursors.Hand : Cursors.Default;
            if (now == hover) return;
            Repaint(hover);
            Repaint(now);
            hover = now;
            tips.SetToolTip(this, now < 0 ? null : Note(tiles[now].Item));
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            Repaint(hover);
            hover = -1;
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            EndEdit(true);
            Focus();
            base.OnMouseDown(e);
            int i = At(e.Location);
            if (i < 0) return;
            focused = i;
            Rectangle r = Place(i);
            if (e.Button == MouseButtons.Right) Change(i, -1);
            else if (e.Button != MouseButtons.Left) return;
            else if (!bag || More(r).Contains(e.Location)) Change(i, 1);
            else if (Less(r).Contains(e.Location)) Change(i, -1);
            else if (Number(r).Contains(e.Location)) StartEdit(i);
            else Invalidate();
        }

        private void Change(int i, int steps)
        {
            if (Step != null && i >= 0 && i < tiles.Count) Step(tiles[i].Item, steps);
        }

        private void StartEdit(int i)
        {
            Rectangle r = Number(Place(i));
            editor.Minimum = Least;
            editor.Maximum = tiles[i].Most;
            editor.Value = tiles[i].Count;
            editor.Bounds = new Rectangle(r.X - Px(20), r.Y - Px(2), r.Width + Px(40), r.Height);
            editing = i;
            editor.Visible = true;
            editor.Focus();
            editor.Select(0, 9);
        }

        // Also when the settings are about to be read
        public void EndEdit(bool keep)
        {
            if (editing < 0) return;
            Tile tile = tiles[editing];
            editing = -1;       // hiding the editor makes it lose the focus, which comes here again
            int value = (int)editor.Value;
            editor.Visible = false;
            if (keep && value != tile.Count && CountTyped != null) CountTyped(tile.Item, value);
        }

        protected override bool IsInputKey(Keys key)
        {
            return key == Keys.Left || key == Keys.Right || key == Keys.Up || key == Keys.Down || base.IsInputKey(key);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (tiles.Count == 0) return;
            int to = focused;
            switch (e.KeyCode)
            {
                case Keys.Left: to--; break;
                case Keys.Right: to++; break;
                case Keys.Up: to = Beside(-1); break;
                case Keys.Down: to = Beside(1); break;
                case Keys.Add: case Keys.Oemplus: case Keys.Enter: case Keys.Space: Change(focused, 1); return;
                case Keys.Subtract: case Keys.OemMinus: case Keys.Delete: Change(focused, -1); return;
                default: return;
            }
            if (to < 0 || to >= tiles.Count) return;
            focused = to;
            Rectangle r = Place(to);
            if (r.Top < 0) AutoScrollPosition = new Point(0, r.Top - AutoScrollPosition.Y);
            else if (r.Bottom > ClientSize.Height) AutoScrollPosition = new Point(0, r.Bottom - AutoScrollPosition.Y - ClientSize.Height);
            Invalidate();
        }

        // The nearest one in the row above or below, -1 if there is none
        private int Beside(int rows)
        {
            int cell = tiles[focused].Cell, best = -1;
            for (int i = 0; i < tiles.Count; i++)
                if (tiles[i].Cell / Columns == cell / Columns + rows && (best < 0
                    || Math.Abs(tiles[i].Cell % Columns - cell % Columns) < Math.Abs(tiles[best].Cell % Columns - cell % Columns))) best = i;
            return best;
        }

        protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
        protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }
    }
}
