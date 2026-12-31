using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace Gorky17Trainer
{
    // The monsters of one battle as pictures in rows, with their number and when they come.
    internal sealed class MonsterStrip
    {
        internal sealed class Kind
        {
            public string Class, When;      // When: "" from the start, "turn 3" or "later"
            public int Count;
            public string Name { get { return Bestiary.Name(Class); } }
        }

        public static readonly Size Room = new Size(50, 42);
        private const int Width = 86, Gap = 3;

        private readonly List<Kind> kinds;
        private readonly string intro;      // a line of text above, "" for none

        public MonsterStrip(List<Kind> kinds, string intro)
        {
            this.kinds = kinds;
            this.intro = intro;
        }

        public static void Add(List<Kind> kinds, string cls, bool later, int turn)
        {
            string when = !later ? "" : turn > 0 ? "turn " + turn : "later";
            Kind same = kinds.Find(k => k.Class.Equals(cls, StringComparison.OrdinalIgnoreCase) && k.When == when);
            if (same == null) kinds.Add(new Kind { Class = cls, When = when, Count = 1 });
            else same.Count++;
        }

        public static string Text(List<Kind> kinds)
        {
            return string.Join(", ", kinds.ConvertAll(k => (k.Count > 1 ? k.Count + " x " : "") + k.Name
                + (k.When == "" ? "" : k.When == "later" ? " (later)" : " (from " + k.When + ")")).ToArray());
        }

        private static float Scale { get { using (Graphics g = Graphics.FromHwnd(IntPtr.Zero)) return g.DpiX / 96; } }

        private static int Columns(int width, float scale) { return Math.Max(1, (int)(width / (Width * scale))); }

        private int TileHeight(float scale, int line)
        {
            return (int)(Room.Height * scale) + line * (kinds.Exists(k => k.When != "") ? 2 : 1) + (int)(Gap * scale);
        }

        private int IntroHeight(int width, Font font)
        {
            return intro == "" ? 0 : TextRenderer.MeasureText(intro, font, new Size(Math.Max(1, width - 8), 0), TextFormatFlags.WordBreak).Height + 4;
        }

        public int Height(int width, Font font)
        {
            float scale = Scale;
            int columns = Columns(width, scale), gap = (int)(Gap * scale);
            return IntroHeight(width, font) + (kinds.Count + columns - 1) / columns * TileHeight(scale, font.Height) + 2 * gap;
        }

        public void Paint(Graphics g, Rectangle cell, Sprites pictures, Font font, Color ink)
        {
            const TextFormatFlags Line = TextFormatFlags.HorizontalCenter | TextFormatFlags.Top | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding;
            float scale = g.DpiX / 96;
            int columns = Columns(cell.Width, scale), wide = (int)(Width * scale), tall = TileHeight(scale, font.Height), gap = (int)(Gap * scale);
            var room = new Size((int)(Room.Width * scale), (int)(Room.Height * scale));
            int top = cell.Y + gap + IntroHeight(cell.Width, font);
            if (intro != "") TextRenderer.DrawText(g, intro, font, new Rectangle(cell.X + 4, cell.Y + 4, cell.Width - 8, top - cell.Y), ink, TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
            using (var bold = new Font(font, FontStyle.Bold))
                for (int i = 0; i < kinds.Count; i++)
                {
                    Kind kind = kinds[i];
                    var tile = new Rectangle(cell.X + i % columns * wide, top + i / columns * tall, wide, tall);
                    Bitmap picture = Bestiary.Picture(pictures, kind.Class, room);
                    if (picture != null)
                        g.DrawImage(picture, tile.X + (wide - picture.Width) / 2, tile.Y + (room.Height - picture.Height) / 2, picture.Width, picture.Height);
                    if (kind.Count > 1)
                        TextRenderer.DrawText(g, "x" + kind.Count, bold, new Point(tile.X + (wide + room.Width) / 2 - gap, tile.Y + room.Height - font.Height), ink, TextFormatFlags.NoPadding);
                    TextRenderer.DrawText(g, kind.Name, font, new Rectangle(tile.X, tile.Y + room.Height, wide, font.Height), ink, Line);
                    if (kind.When != "")
                        TextRenderer.DrawText(g, kind.When, font, new Rectangle(tile.X, tile.Y + room.Height + font.Height, wide, font.Height), ink, Line);
                }
        }
    }
}
