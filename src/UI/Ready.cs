using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

namespace Gorky17Trainer
{
    // What takes long to draw, kept as it was drawn last: a wall of the game's texture and its pictures in the size they are shown in.
    internal sealed class Ready : IDisposable
    {
        private readonly Dictionary<Bitmap, Bitmap> pictures = new Dictionary<Bitmap, Bitmap>();
        private Bitmap wall, texture;

        public void Wall(Graphics g, Bitmap from, Size size, Rectangle part)
        {
            if (from == null || size.Width < 1 || size.Height < 1) return;
            if (wall == null || texture != from || wall.Size != size)
            {
                if (wall != null) wall.Dispose();
                texture = from;
                wall = new Bitmap(size.Width, size.Height, PixelFormat.Format32bppPArgb);
                using (Graphics w = Graphics.FromImage(wall))
                using (var brush = new TextureBrush(from, WrapMode.TileFlipXY)) w.FillRectangle(brush, 0, 0, size.Width, size.Height);
            }
            g.DrawImage(wall, part, part, GraphicsUnit.Pixel);
        }

        public void Picture(Graphics g, Bitmap from, float x, float y, float width, float height)
        {
            var size = new Size(Math.Max(1, (int)Math.Round(width)), Math.Max(1, (int)Math.Round(height)));
            Bitmap picture;
            if (!pictures.TryGetValue(from, out picture) || picture.Size != size)
            {
                if (picture != null) picture.Dispose();
                pictures[from] = picture = new Bitmap(size.Width, size.Height, PixelFormat.Format32bppPArgb);
                using (Graphics p = Graphics.FromImage(picture))
                {
                    p.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    p.DrawImage(from, 0, 0, size.Width, size.Height);
                }
            }
            g.DrawImage(picture, new Rectangle((int)Math.Round(x), (int)Math.Round(y), size.Width, size.Height));
        }

        public void Dispose()
        {
            if (wall != null) wall.Dispose();
            wall = null;
            foreach (Bitmap picture in pictures.Values) picture.Dispose();
            pictures.Clear();
        }
    }
}
