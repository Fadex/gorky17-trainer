using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace Gorky17Trainer
{
    // The friendly characters, by their portraits from the game's inventory.
    internal sealed class PartyBar : Control
    {
        private static readonly Color Ink = Color.FromArgb(226, 220, 200), Brass = Color.FromArgb(214, 186, 112);

        private readonly List<string> names = new List<string>();
        private readonly List<Bitmap> pictures = new List<Bitmap>();
        private readonly Font small = Zoom.Font(8f);
        private readonly float scale;
        private Bitmap background;
        private int selected = -1, hover = -1;

        public event Action Chosen;

        public PartyBar()
        {
            scale = Zoom.Scale();
            DoubleBuffered = true;
            ResizeRedraw = true;
            BackColor = Color.FromArgb(44, 46, 48);
            Height = 96;
            SetStyle(ControlStyles.Selectable, true);
            TabStop = true;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                small.Dispose();
                ready.Dispose();
            }
            base.Dispose(disposing);
        }

        private int Px(int n) { return (int)Math.Round(n * scale); }

        public int Selected
        {
            get { return selected; }
            set
            {
                selected = value;
                Invalidate();
                if (Chosen != null) Chosen();
            }
        }

        public void Clear(Bitmap texture)
        {
            background = texture;
            names.Clear();
            pictures.Clear();
        }

        public void Add(string name, Bitmap picture)
        {
            names.Add(name);
            pictures.Add(picture);
        }

        private Rectangle Place(int i)
        {
            int width = Math.Min(Px(96), (ClientSize.Width - Px(4)) / Math.Max(1, names.Count));
            return new Rectangle(Px(2) + i * width, 0, width, ClientSize.Height);
        }

        private int At(Point p)
        {
            for (int i = 0; i < names.Count; i++) if (Place(i).Contains(p)) return i;
            return -1;
        }

        private readonly Ready ready = new Ready();

        private void Repaint(int i) { if (i >= 0 && i < names.Count) Invalidate(Place(i)); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            ready.Wall(g, background, ClientSize, Rectangle.Intersect(e.ClipRectangle, ClientRectangle));
            for (int i = 0; i < names.Count; i++)
            {
                if (!Place(i).IntersectsWith(e.ClipRectangle)) continue;
                Rectangle r = Rectangle.Inflate(Place(i), -Px(2), -Px(3));
                bool on = i == selected;
                using (var fill = new SolidBrush(Color.FromArgb(on ? 70 : i == hover ? 40 : 0, Color.White))) g.FillRectangle(fill, r);
                Bitmap picture = pictures[i];
                const TextFormatFlags Middle = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix;
                if (picture == null)        // nobody the game has a portrait of
                    TextRenderer.DrawText(g, names[i], small, r, Ink, Middle | TextFormatFlags.WordBreak);
                else
                {
                    float w = picture.Width * scale * 0.78f, h = picture.Height * scale * 0.78f;
                    ready.Picture(g, picture, r.X + (r.Width - w) / 2, r.Bottom - Px(17) - h, w, h);
                    TextRenderer.DrawText(g, names[i], small, new Rectangle(r.X, r.Bottom - Px(17), r.Width, Px(16)), on ? Color.White : Ink, Middle);
                }
                if (on) using (var line = new Pen(Brass, Math.Max(2, Px(2)))) g.DrawRectangle(line, r);
            }
            if (Focused && ShowFocusCues && selected >= 0) ControlPaint.DrawFocusRectangle(g, Rectangle.Inflate(Place(selected), -Px(5), -Px(6)), Ink, Color.Transparent);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            int now = At(e.Location);
            Cursor = now >= 0 ? Cursors.Hand : Cursors.Default;
            if (now == hover) return;
            Repaint(hover);
            Repaint(now);
            hover = now;
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            Repaint(hover);
            hover = -1;
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            Focus();
            base.OnMouseDown(e);
            int i = At(e.Location);
            if (i >= 0 && i != selected) Selected = i;
        }

        protected override bool IsInputKey(Keys key) { return key == Keys.Left || key == Keys.Right || base.IsInputKey(key); }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            int to = selected + (e.KeyCode == Keys.Right ? 1 : e.KeyCode == Keys.Left ? -1 : 0);
            if (to != selected && to >= 0 && to < names.Count) Selected = to;
        }

        protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
        protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }
    }
}
