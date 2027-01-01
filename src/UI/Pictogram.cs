using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;

namespace Gorky17Trainer
{
    // Small icons by number: those of the game (frames of EnemyFeature.Icons), and our own in the same style for what it has none for.
    internal static class Pictogram
    {
        public const int Melee = 100, Ranged = 101, Area = 102, Twice = 103, Fuel = 104, Match = 105, Bomb = 106, Tick = 107, Once = 108, Endless = 109;
        public const int Bullet = InGame + 44, Recharging = InGame + 45, Charge = InGame + 46;     // as in the game's battle screen
        private const int InGame = 200;

        private static readonly Dictionary<int, Bitmap> Drawn = new Dictionary<int, Bitmap>();

        public static Bitmap Get(Sprites game, int number)
        {
            if (number < Melee) return game.Get(EnemyFeature.Icons, number);
            if (number >= InGame) return game.Get("game_box.spr", number - InGame);
            Bitmap icon;
            if (!Drawn.TryGetValue(number, out icon)) Drawn[number] = icon = Draw(Own[number - Melee]);
            return icon;
        }

        private static Bitmap Draw(string[] rows)
        {
            var icon = new Bitmap(16, 16, PixelFormat.Format32bppArgb);
            for (int y = 0; y < 16; y++)
                for (int x = 0; x < 16; x++) icon.SetPixel(x, y, Ink(rows[y][x]));
            return icon;
        }

        private static Color Ink(char c)
        {
            switch (c)
            {
                case 'K': return Color.FromArgb(24, 24, 28);
                case 'W': return Color.FromArgb(244, 246, 250);
                case 'L': return Color.FromArgb(186, 198, 212);
                case 'G': return Color.FromArgb(112, 124, 140);
                case 'Y': return Color.FromArgb(255, 214, 64);
                case 'O': return Color.FromArgb(246, 138, 32);
                case 'D': return Color.FromArgb(150, 52, 20);
                case 'B': return Color.FromArgb(140, 84, 40);
                case 'R': return Color.FromArgb(226, 48, 48);
                case 'M': return Color.FromArgb(126, 20, 24);
                case 'T': return Color.FromArgb(222, 184, 128);
                case 'V': return Color.FromArgb(122, 144, 62);
                case 'U': return Color.FromArgb(172, 192, 96);
                case 'S': return Color.FromArgb(78, 94, 38);
                default: return Color.Transparent;
            }
        }

        private static readonly string[][] Own =
        {
            new[]       // a blade
            {
                "............KKKK",
                "...........KWLGK",
                "..........KWLGK.",
                ".........KWLGK..",
                "........KWLGK...",
                ".......KWLGK....",
                "......KWLGK.....",
                ".KK..KWLGK......",
                "KYYKKWLGK.......",
                ".KYYKLGK........",
                "..KYYKK.........",
                "..KBYYK.........",
                ".KBBKYYK........",
                "KBBK.KYYK.......",
                "KBK...KK........",
                ".K.............."
            },
            new[]       // a crosshair
            {
                ".......RR.......",
                ".......RR.......",
                ".....RRRRRR.....",
                "...RRRMRRMRRR...",
                "...RM..RR..MR...",
                "..RR...RR...RR..",
                "..RM........MR..",
                "RRRRRR.RR.RRRRRR",
                "RRRRRR.RR.RRRRRR",
                "..RM........MR..",
                "..RR...RR...RR..",
                "...RM..RR..MR...",
                "...RRRMRRMRRR...",
                ".....RRRRRR.....",
                ".......RR.......",
                ".......RR......."
            },
            new[]       // a blast
            {
                ".......DD.......",
                ".DD....DD....DD.",
                ".DOD..DOOD..DOD.",
                "..DOODDYYDDOOD..",
                "..DOYYOYYOYYOD..",
                "...DYYYYYYYYD...",
                "..DDOYWWWWYODD..",
                "DDOYYYWWWWYYYODD",
                "DDOYYYWWWWYYYODD",
                "..DDOYWWWWYODD..",
                "...DYYYYYYYYD...",
                "..DOYYOYYOYYOD..",
                "..DOODDYYDDOOD..",
                ".DOD..DOOD..DOD.",
                ".DD....DD....DD.",
                ".......DD......."
            },
            new[]       // x2
            {
                "................",
                "................",
                ".......KKKKKKKK.",
                "......KKYYYYYYKK",
                "......KYYKKKYYYK",
                "......KKKK.KKYYK",
                "KKK.KKK....KYYYK",
                "KYYKYYK...KYYYKK",
                "KKYYYKK..KYYYKK.",
                ".KKYKK..KYYYKK..",
                "KKYYYKKKYYYKKKKK",
                "KYYKYYKKYYYYYYYK",
                "KYYKYYKKYYYYYYYK",
                "KKKKKKKKKKKKKKKK",
                "................",
                "................"
            },
            new[]       // a fuel can
            {
                "................",
                "...KKKKKK..KKK..",
                "...KUUUUK.KGLGK.",
                "...KUKKUK.KGGK..",
                "..KKUKKUKKKGK...",
                ".KUUUUUUUUUVK...",
                ".KUVVVVVVVVVSK..",
                ".KUVKVVVVKVVSK..",
                ".KUVVKVVKVVVSK..",
                ".KUVVVKKVVVVSK..",
                ".KUVVVKKVVVVSK..",
                ".KUVVKVVKVVVSK..",
                ".KUVKVVVVKVVSK..",
                ".KUVVVVVVVVVSK..",
                ".KVSSSSSSSSSSK..",
                "..KKKKKKKKKKK..."
            },
            new[]       // a burning match
            {
                "..........OO....",
                ".........OYO....",
                ".........OYYO...",
                "........OYYYO...",
                "........OYWYYO..",
                "........OYWWYO..",
                ".........OYYO...",
                ".........KRRK...",
                "........KRRMK...",
                ".......KTTBK....",
                "......KTTBK.....",
                ".....KTTBK......",
                "....KTTBK.......",
                "...KTTBK........",
                "..KTTBK.........",
                "..KKKK.........."
            },
            new[]       // a bomb
            {
                "............Y...",
                "..........Y.O.Y.",
                "...........OWO..",
                "........BBBB.OY.",
                ".......B....Y...",
                ".....KGGGK......",
                "....KGGGGGK.....",
                "...KGLLGGGGK....",
                "..KGLWLGGGGGK...",
                "..KGLLGGGGGGK...",
                "..KGGGGGGGGGK...",
                "..KGGGGGGGGGK...",
                "...KGGGGGGGK....",
                "....KGGGGGK.....",
                ".....KKKKK......",
                "................"
            },
            new[]       // a tick
            {
                "................",
                "................",
                ".............SS.",
                "............SUUS",
                "...........SUUVS",
                "..........SUUVS.",
                ".........SUUVS..",
                ".SS.....SUUVS...",
                "SUUS...SUUVS....",
                "SVUUS.SUUVS.....",
                ".SVUUSUUVS......",
                "..SVUUUVS.......",
                "...SVUVS........",
                "....SVS.........",
                ".....S..........",
                "................"
            },
            new[]       // x1
            {
                "................",
                "................",
                ".........KKKK...",
                "........KKYYK...",
                ".......KKYYYK...",
                ".......KYYYYK...",
                "KKK.KKKKKKYYK...",
                "KYYKYYK..KYYK...",
                "KKYYYKK..KYYK...",
                ".KKYKK...KYYK...",
                "KKYYYKK.KKYYKK..",
                "KYYKYYK.KYYYYK..",
                "KYYKYYK.KYYYYK..",
                "KKKKKKK.KKKKKK..",
                "................",
                "................"
            },
            new[]       // without end
            {
                "................",
                "................",
                "................",
                "................",
                "..KKKK....KKKK..",
                ".KLLLLK..KLLLLK.",
                "KLLKKLLKKLLKKLLK",
                "KLK..KLLLLK..KLK",
                "KLK..KLLLLK..KLK",
                "KLLKKLLKKLLKKLLK",
                ".KLLLLK..KLLLLK.",
                "..KKKK....KKKK..",
                "................",
                "................",
                "................",
                "................"
            }
        };
    }
}
