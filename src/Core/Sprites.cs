using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;

namespace Gorky17Trainer
{
    // The game's own pictures, from dat\common\sprite.dat. They are read from the user's copy of the game and
    // are not part of the trainer. A picture that is missing or cannot be read is null.
    //
    // A sprite: "spr1", uint32, uint32 number of frames, uint32 start of the first frame; then for each frame
    // uint16 width (highest bit: not compressed), uint16 height and, but for the last one, uint32 end of its data.
    internal sealed class Sprites
    {
        private const int MostPixels = 4096;    // on one side

        private readonly string path;
        private readonly Dictionary<string, Bitmap> loaded = new Dictionary<string, Bitmap>(StringComparer.OrdinalIgnoreCase);
        private Dictionary<string, Entry> table;

        public Sprites(string gameDir) { path = Path.Combine(gameDir, @"dat\common\sprite.dat"); }

        // Each icon has a big (0) and a small (1) frame.
        public Bitmap Icon(string name, int frame) { return Get(@"icons\" + name + ".spr", frame); }

        public Bitmap Get(string name, int frame)
        {
            string key = name + "|" + frame;
            Bitmap picture;
            if (loaded.TryGetValue(key, out picture)) return picture;
            try { picture = Read(name, frame); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            catch (ArgumentException) { }           // these two: not what a sprite looks like
            catch (IndexOutOfRangeException) { }
            loaded[key] = picture;
            return picture;
        }

        // The same made to fit, never bigger than it is
        public Bitmap Small(string name, int frame, Size room)
        {
            string key = name + "|" + frame + "|" + room;
            Bitmap small;
            if (loaded.TryGetValue(key, out small)) return small;
            Bitmap picture = Get(name, frame);
            if (picture != null)
            {
                float fit = Math.Min(1, Math.Min((float)room.Width / picture.Width, (float)room.Height / picture.Height));
                small = new Bitmap(Math.Max(1, (int)(picture.Width * fit)), Math.Max(1, (int)(picture.Height * fit)), PixelFormat.Format32bppArgb);
                using (Graphics g = Graphics.FromImage(small))
                {
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    g.DrawImage(picture, 0, 0, small.Width, small.Height);
                }
            }
            loaded[key] = small;
            return small;
        }

        private Bitmap Read(string name, int frame)
        {
            using (var s = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            {
                if (table == null)
                {
                    var found = new Dictionary<string, Entry>(StringComparer.OrdinalIgnoreCase);
                    foreach (Entry e in GameArchive.ReadTable(s)) found[e.Name] = e;
                    table = found;
                }
                Entry entry;
                if (!table.TryGetValue(name, out entry) || entry.Offset + (long)entry.Size > s.Length) return null;
                return Decode(GameArchive.ReadData(s, entry.Offset, entry.Size), frame);
            }
        }

        private static Bitmap Decode(byte[] d, int frame)
        {
            if (GameArchive.Text.GetString(d, 0, 4) != "spr1" || frame >= BitConverter.ToInt32(d, 8)) return null;
            int record = 16 + frame * 8, at = BitConverter.ToInt32(d, frame == 0 ? 12 : record - 4);
            int width = BitConverter.ToUInt16(d, record), height = BitConverter.ToUInt16(d, record + 2);
            bool raw = (width & 0x8000) != 0;
            width &= 0x7fff;
            if (width == 0 || height == 0 || width > MostPixels || height > MostPixels) return null;

            var pixels = new int[width * height];
            if (raw)
            {
                uint clear = BitConverter.ToUInt32(d, at);
                at += 4;
                for (int i = 0; i < pixels.Length; i++, at += 2)
                    if (BitConverter.ToUInt16(d, at) != clear) pixels[i] = Color(d, at);
            }
            else
                for (int y = 0; y < height; y++)
                {
                    // A row: its length in words, then runs of pixels until a 0
                    int next = at + 2 * BitConverter.ToUInt16(d, at), x = y * width;
                    at += 2;
                    for (int run; (run = BitConverter.ToUInt16(d, at)) != 0; )
                    {
                        at += 2;
                        int kind = run >> 14, n = run & 0x3fff;
                        if (x + n > (y + 1) * width) return null;
                        if (kind == 3) for (int i = 0; i < n; i++, at += 2) pixels[x + i] = Color(d, at);
                        else if (kind == 2)
                        {
                            for (int i = 0; i < n; i++) pixels[x + i] = Color(d, at);
                            at += 2;
                        }
                        x += n;
                    }
                    at = next;
                }

            var picture = new Bitmap(width, height, PixelFormat.Format32bppArgb);
            BitmapData bits = picture.LockBits(new Rectangle(0, 0, width, height), ImageLockMode.WriteOnly, picture.PixelFormat);
            Marshal.Copy(pixels, 0, bits.Scan0, pixels.Length);
            picture.UnlockBits(bits);
            return picture;
        }

        private static int Color(byte[] d, int at)
        {
            int c = BitConverter.ToUInt16(d, at), r = c >> 11, g = (c >> 5) & 63, b = c & 31;
            return unchecked((int)0xff000000) | (r * 255 / 31) << 16 | (g * 255 / 63) << 8 | b * 255 / 31;
        }
    }
}
