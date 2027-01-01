using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace Gorky17Trainer
{
    // The contents of a cell as pictures in rows, each with its name, how many there are and a remark.
    internal sealed class PictureStrip
    {
        internal sealed class Item
        {
            public string Name, Remark = "";
            public int Count = 1;
            public Func<Size, Bitmap> Picture;      // to fit into that room; may return null
        }

        private const int Gap = 3;
        private const TextFormatFlags Line = TextFormatFlags.HorizontalCenter | TextFormatFlags.Top | TextFormatFlags.EndEllipsis
            | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding;

        private readonly List<Item> items;
        private readonly string intro;      // text above, "" for none
        private readonly Size room;         // for a picture
        private readonly int width;         // of an item with its name

        public PictureStrip(List<Item> items, string intro, Size room, int width)
        {
            this.items = items;
            this.intro = intro;
            this.room = room;
            this.width = width;
        }

        private int Columns(int cell, float scale) { return Math.Max(1, (int)(cell / (width * scale))); }

        // A name too long for one line is split at its last space.
        private bool Splits(string name, Font font, float scale)
        {
            return name.IndexOf(' ') > 0 && TextRenderer.MeasureText(name, font, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding).Width > width * scale;
        }

        // Height of the row of pictures that begins with this item
        private int RowHeight(int first, int columns, Font font, float scale, out int names)
        {
            names = 1;
            int remarks = 0;
            for (int i = first; i < Math.Min(items.Count, first + columns); i++)
            {
                if (Splits(items[i].Name, font, scale)) names = 2;
                if (items[i].Remark != "") remarks = 1;
            }
            return (int)((room.Height + Gap) * scale) + (names + remarks) * font.Height;
        }

        private int IntroHeight(int cell, Font font)
        {
            return intro == "" ? 0 : TextRenderer.MeasureText(intro, font, new Size(Math.Max(1, cell - 8), 0), TextFormatFlags.WordBreak).Height + 4;
        }

        public int Height(int cell, Font font, float scale)
        {
            int columns = Columns(cell, scale), height = IntroHeight(cell, font) + (int)(2 * Gap * scale), names;
            for (int i = 0; i < items.Count; i += columns) height += RowHeight(i, columns, font, scale, out names);
            return height;
        }

        public void Paint(Graphics g, Rectangle cell, Font font, Color ink, Color paper, float scale)
        {
            int columns = Columns(cell.Width, scale), wide = (int)(width * scale), gap = (int)(Gap * scale), names = 1, tall = 0;
            var fit = new Size((int)(room.Width * scale), (int)(room.Height * scale));
            int top = cell.Y + gap + IntroHeight(cell.Width, font);
            if (intro != "")
                TextRenderer.DrawText(g, intro, font, new Rectangle(cell.X + 4, cell.Y + 4, cell.Width - 8, top - cell.Y), ink,
                    TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
            using (var bold = new Font(font, FontStyle.Bold))
            using (var behind = new SolidBrush(Color.FromArgb(200, paper)))      // keeps the number readable on a dark picture
                for (int i = 0; i < items.Count; i++)
                {
                    if (i % columns == 0)
                    {
                        top += tall;
                        tall = RowHeight(i, columns, font, scale, out names);
                    }
                    Item item = items[i];
                    int left = cell.X + i % columns * wide, y = top + fit.Height;
                    Bitmap picture = item.Picture(fit);
                    if (picture != null)
                        g.DrawImage(picture, left + (wide - picture.Width) / 2, top + (fit.Height - picture.Height) / 2, picture.Width, picture.Height);
                    if (item.Count > 1)
                    {
                        string count = "x" + item.Count;
                        int size = TextRenderer.MeasureText(count, bold, Size.Empty, TextFormatFlags.NoPadding).Width;
                        int beside = Math.Min(left + (wide + fit.Width) / 2 - gap, left + wide - size);
                        g.FillRectangle(behind, beside - 1, y - font.Height, size + 2, font.Height);
                        TextRenderer.DrawText(g, count, bold, new Point(beside, y - font.Height), ink, TextFormatFlags.NoPadding);
                    }
                    int split = Splits(item.Name, font, scale) ? item.Name.LastIndexOf(' ') : item.Name.Length;
                    TextRenderer.DrawText(g, item.Name.Substring(0, split), font, new Rectangle(left, y, wide, font.Height), ink, Line);
                    if (split < item.Name.Length)
                        TextRenderer.DrawText(g, item.Name.Substring(split + 1), font, new Rectangle(left, y + font.Height, wide, font.Height), ink, Line);
                    if (item.Remark != "")
                        TextRenderer.DrawText(g, item.Remark, font, new Rectangle(left, y + names * font.Height, wide, font.Height), ink, Line);
                }
        }
    }
}
