using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Windows.Forms;

namespace Gorky17Trainer
{
    // The head of the Setup page: the game's logo on a piece of its menu, or plain letters if the user's copy has no such pictures.
    internal sealed class Banner : Control
    {
        private const string Word = "TRAINER";

        // In the picture of the menu: the part between these rows, its left pipes, left frame, plate, right frame and right pipes
        private const int Top0 = 176, High = 126, PipeWidth = 60, PipeRight = 632, FrameLeft = 120, PlateLeft = 216, PlateRight = 440, FrameRight = 560, Whole = 640;

        private Bitmap menu, logo, drawn;

        public Banner()
        {
            Dock = DockStyle.Top;
            SetStyle(ControlStyles.Selectable, false);
            SetStyle(ControlStyles.Opaque | ControlStyles.ResizeRedraw | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer, true);
        }

        public void Use(Sprites pictures)
        {
            menu = pictures.Get("menu.spr", 0);
            if (menu != null && (menu.Width != Whole || menu.Height < Top0 + High)) menu = null;
            logo = pictures.Texture("gorky.3df");
            Forget();
            Invalidate();
        }

        private void Forget()
        {
            if (drawn != null) drawn.Dispose();
            drawn = null;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) Forget();
            base.Dispose(disposing);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            if (Width < 1 || Height < 1) return;
            if (drawn == null || drawn.Size != Size)
            {
                Forget();
                drawn = new Bitmap(Width, Height);
                using (Graphics g = Graphics.FromImage(drawn)) Draw(g);
            }
            e.Graphics.DrawImageUnscaled(drawn, 0, 0);
        }

        private void Draw(Graphics g)
        {
            g.Clear(Color.Black);
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode = PixelOffsetMode.Half;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Stars(g);

            float s = (float)Height / High, logoHeight = Height * 0.74f, logoWidth = logo == null ? 0 : logoHeight * logo.Width / logo.Height;
            using (var big = new Font("Impact", Height * 0.5f, GraphicsUnit.Pixel))
            {
                string first = logo == null ? "GORKY 17" : "";
                float gap = Height * 0.16f, firstWidth = logo == null ? g.MeasureString(first, big).Width : logoWidth, wordWidth = g.MeasureString(Word, big).Width;
                float inner = firstWidth + gap + wordWidth, left = (Width - inner) / 2;
                if (menu != null) Machine(g, s, left - gap, inner + 2 * gap);
                if (logo != null)
                    using (var shadow = new ImageAttributes())
                    {
                        shadow.SetColorMatrix(new ColorMatrix { Matrix00 = 0, Matrix11 = 0, Matrix22 = 0 });
                        float off = Height / 28f;
                        g.DrawImage(logo, new[] { new PointF(left + off, (Height - logoHeight) / 2 + off), new PointF(left + off + logoWidth, (Height - logoHeight) / 2 + off),
                            new PointF(left + off, (Height + logoHeight) / 2 + off) }, new RectangleF(0, 0, logo.Width, logo.Height), GraphicsUnit.Pixel, shadow);
                    }
                if (logo != null) g.DrawImage(logo, left, (Height - logoHeight) / 2, logoWidth, logoHeight);
                else Letters(g, first, big, left, Color.White, Color.FromArgb(120, 130, 145));
                Letters(g, Word, big, left + firstWidth + gap, Color.FromArgb(206, 255, 120), Color.FromArgb(46, 140, 40));
            }
            // The lines of an old screen
            using (var dim = new SolidBrush(Color.FromArgb(46, 0, 0, 0)))
                for (int y = 0; y < Height; y += 3) g.FillRectangle(dim, 0, y, Width, 1);
        }

        private void Stars(Graphics g)
        {
            var random = new Random(17);
            for (int i = 0; i < Width * Height / 420; i++)
            {
                int light = random.Next(50, 210);
                using (var star = new SolidBrush(Color.FromArgb(light, light, Math.Min(255, light + 30))))
                    g.FillRectangle(star, random.Next(Width), random.Next(Height), 1 + random.Next(2) * random.Next(2), 1);
            }
        }

        // The plate is made as wide as needed, and pipes lead from it to both ends.
        private void Machine(Graphics g, float s, float left, float width)
        {
            float frame = (PlateLeft - FrameLeft) * s, frameRight = (FrameRight - PlateRight) * s, right = left + width;
            float end = left - frame - (FrameLeft - PipeWidth) * s, start = right + frameRight + (PipeRight - FrameRight) * s;
            for (int i = 0; end > 0; i++, end -= PipeWidth * s) Piece(g, 0, PipeWidth, end - PipeWidth * s, PipeWidth * s, i % 2 == 0);
            if (start < Width) Piece(g, PipeRight, Whole, start, Width - start, false);
            Part(g, PipeWidth, FrameLeft, left - frame - (FrameLeft - PipeWidth) * s, s);
            Part(g, FrameRight, PipeRight, right + frameRight, s);
            int pieces = Math.Max(1, (int)Math.Round(width / ((PlateRight - PlateLeft) * s)));
            for (int i = 0; i < pieces; i++)
            {
                float w = width / pieces;
                Piece(g, PlateLeft, PlateRight, left + i * w, w, i % 2 == 1);
            }
            using (var shade = new SolidBrush(Color.FromArgb(135, 8, 8, 12))) g.FillRectangle(shade, left - 1, 0, width + 2, Height);
            Part(g, FrameLeft, PlateLeft, left - frame, s);
            Part(g, PlateRight, FrameRight, right, s);
        }

        private void Part(Graphics g, int from, int to, float x, float s) { Piece(g, from, to, x, (to - from) * s, false); }

        // Neighbours of the same kind are mirrored in turn, so that they fit together.
        private void Piece(Graphics g, int from, int to, float x, float width, bool mirrored)
        {
            float a = mirrored ? x + width + 1 : x, b = mirrored ? x : x + width + 1;
            g.DrawImage(menu, new[] { new PointF(a, 0), new PointF(b, 0), new PointF(a, Height) },
                new RectangleF(from, Top0, to - from, High), GraphicsUnit.Pixel);
        }

        private void Letters(Graphics g, string text, Font font, float x, Color light, Color dark)
        {
            SizeF size = g.MeasureString(text, font);
            var box = new RectangleF(x, (Height - size.Height) / 2, size.Width, size.Height);
            using (var path = new GraphicsPath())
            {
                path.AddString(text, font.FontFamily, (int)font.Style, font.Size, box.Location, StringFormat.GenericDefault);
                using (var edge = new Pen(Color.FromArgb(200, 0, 0, 0), Height / 16f) { LineJoin = LineJoin.Round }) g.DrawPath(edge, path);
                using (var fill = new LinearGradientBrush(box, light, dark, LinearGradientMode.Vertical)) g.FillPath(fill, path);
            }
        }
    }
}
