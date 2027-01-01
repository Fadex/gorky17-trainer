using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;

namespace Gorky17Trainer
{
    // Where new reinforcements can step into each battle without walking through walls, boats or fences. Chosen by looking
    // at the game's pictures of the battlefields: mostly from outside the picture, through doors and out of hatches.
    internal static class Ways
    {
        // "3-9,8-10 +0,5": squares x 3 to 9, y 8 to 10, each reached from 5 squares further down.
        // "3-4,1-3 @3,-3": any of these squares, always from square 3,-3, like a door. A star at the end: over a wall, a fence or water, only for those that fly.
        private static readonly Dictionary<string, string> Table = new Dictionary<string, string>
        {
            { "01__port_barge", "0-1,5-7 +2,0; 1-3,11-13 @2,14; 3-3,1-1 +4,0; 0-1,1-13 -4,0*" },                 // the hold, a hatch, the plank
            { "01__port_castlegate", "2-9,8-10 +0,5; 2-3,8-9 -5,0" },
            { "01__port_store", "3-7,11-12 +0,4; 10-11,10-12 +0,4; 15-17,2-4 +5,0; 0-2,1-6 -5,0" },
            { "01__port_truck", "1-4,13-18 -6,0; 3-10,17-19 +0,5; 8-9,0-2 +0,-6; 11-12,8-16 +5,0*" },
            { "01__port_citadel", "0-3,6-8 @-3,6; 0-2,10-11 @-2,9; 5-5,14-15 +0,4; 4-5,5-15 +5,0*" },             // two doors
            { "01__port_trabant", "5-11,1-3 +0,-5; 1-3,5-18 -4,0; 5-6,20-21 +0,6; 8-12,21-23 +0,5" },
            { "01__port_bulldozer2", "9-15,10-12 +0,5; 5-7,10-11 +0,4; 14-16,8-11 +5,0; 16-18,2-4 +0,-5; 3-6,0-2 +0,-6*" },
            { "01__port_courtyard", "3-4,0-3 @2,-3; 12-15,5-12 +5,0; 8-13,14-16 +0,5; 5-7,15-17 +0,5" },          // a door
            { "01__port_silos", "0-2,4-9 -5,0; 1-8,8-10 +0,5; 7-9,6-8 +5,0" },
            { "01__port_park", "4-8,28-31 +0,5; 15-18,11-17 +6,0; 16-18,5-9 +6,0; 14-16,19-25 +6,0; 6-7,5-7 +0,-7; 14-17,5-7 +0,-7; 2-3,19-25 -5,0*" },
            { "02__sewers_shogoth", "0-3,0-0 @-1,0; 0-2,0-0 @-1,2; 0-2,5-5 @-1,3; 1-5,5-5 @-1,2*; 1-5,0-0 @-1,3*" },                               // a ladder and the tunnel
            { "03__museum_child", "2-12,8-13 +0,6; 0-2,4-7 +0,5; 13-16,9-12 +5,0; 11-14,0-2 +6,0" },
            { "03__museum_corner", "5-10,11-13 +0,5; 11-14,9-13 +0,6; 2-4,1-3 -4,0; 13-14,5-9 +5,0*" },
            { "03__museum_fatman", "10-11,2-9 +5,0; 8-11,11-14 +5,0; 2-4,13-16 -5,0" },
            { "03__museum_guard", "0-2,6-7 -5,0; 1-4,13-15 +0,5; 14-16,11-14 +0,5; 15-16,9-14 +5,0" },             // a passage
            { "03__museum_lumber", "9-18,15-17 +0,5; 0-2,2-8 -6,0" },
            { "03__museum_medusa'sdeath", "8-11,2-8 +5,0; 8-10,9-11 +0,5" },
            { "03__museum_monitor", "4-6,0-2 +0,-4; 1-3,11-12 -5,0; 5-7,15-18 +0,5; 10-13,14-16 +0,5; 14-16,11-13 +5,0; 13-14,7-9 +6,0*" },     // a passage
            { "03__museum_monuments", "3-15,15-17 +0,6; 0-2,14-17 -6,0; 0-3,1-4 -6,0; 3-9,0-2 +0,-5; 25-27,2-7 +5,0" },
            { "03__museum_orangecard", "16-22,14-16 +0,5; 20-22,11-15 +6,0; 15-20,1-4 +0,-5" },
            { "03__museum_osdn", "26-28,7-14 +5,0; 7-12,18-20 +0,5; 16-24,4-8 +0,-5; 1-3,1-4 -9,0" },
            { "03__museum_stairs", "6-12,16-19 +0,5; 14-19,16-19 +0,5; 18-20,7-8 +5,0; 18-20,13-16 +5,0; 19-20,2-6 +5,0; 3-5,9-12 -5,0" },
            { "03__museum_chopper", "3-6,1-3 +0,-4; 7-8,2-4 +0,-5; 3-8,16-18 +0,4; 15-17,6-17 +4,0*" },
            { "03__museum_stinger", "0-3,13-16 +0,5; 4-7,12-15 +0,5; 6-7,9-15 +4,0*" },
            { "04__city_backofvideoshop", "6-8,0-1 @8,-4; 2-4,3-9 -5,0; 2-5,9-11 +0,5; 5-9,8-10 +0,5*" },                          // a door
            { "04__city_crossing", "6-13,2-4 +0,-6; 1-3,19-26 -5,0; 1-7,25-27 +0,6; 18-21,19-25 +7,0; 10-15,28-31 +0,6; 17-19,5-13 +7,0*" },
            { "04__city_factoryentrance", "24-27,4-6 +7,0; 1-9,0-1 +0,-5; 1-3,2-6 -4,0" },
            { "04__city_highway", "18-20,0-3 +6,0; 19-20,1-5 +5,-2; 12-17,0-2 +0,-6*; 14-18,6-9 +0,6*" },
            { "04__city_streentotenenment", "2-13,6-8 +0,5; 0-2,5-7 -5,0; 17-18,2-7 +5,0" },
            { "04__city_passing", "4-6,8-12 +0,5" },
            { "04__city_trapatthetruck", "0-2,0-4 +0,-7; 6-7,0-3 +0,-5; 6-7,6-15 +5,0*" },
            { "04__city_hotelentrance", "0-2,2-13 -5,0; 0-2,25-30 -5,0; 1-5,29-32 +0,5; 6-7,12-14 +4,0" },         // the hotel
            { "04__city_hotelroof", "0-1,0-3 -5,0*; 0-1,0-2 +0,-5*; 1-3,4-5 +0,8*" },
            { "04__elevator_messiah", "3-5,8-12 -6,0; 5-9,22-26 +0,6; 1-3,15-21 -5,0*" },
            { "05__lab_rightlowercorner", "1-5,23-25 +0,5; 5-7,18-22 +5,0; 5-6,2-4 @9,0; 0-1,15-24 -5,0*" },
            { "05__lab_incubus", "0-2,15-21 -5,0; 0-2,25-30 -5,0; 0-1,22-24 -5,0; 4-13,31-33 +0,5; 17-19,26-32 +6,0; 11-12,0-2 +0,-5" },
            { "05__lab_group3", "5-8,2-5 -5,0; 3-6,6-9 -6,0; 2-4,10-16 -5,0; 2-9,16-18 +0,5; 16-18,2-4 +0,-5; 20-23,9-10 +5,0; 12-14,19-21 +0,5" },
            { "05__lab_lamare", "8-9,0-2 +0,-3; 0-2,7-10 -5,0; 13-15,6-8 +5,0; 2-14,8-10 +0,5*" },               // a door and open gates
            { "05__lab_thelastbattle", "8-9,0-2 +0,-3; 0-2,7-10 -5,0; 13-15,6-8 +5,0; 2-14,8-10 +0,5*" }
        };

        private static readonly Regex Hint = new Regex(@"(-?\d+)-(\d+),(\d+)-(\d+) ([@+]?-?\d+),(-?\d+)(\*?)");

        // Every square in such a place for a monster of this size, whether it is free or not
        public static List<Arrival> Of(string level, int size, bool flies)
        {
            var result = new List<Arrival>();
            string text;
            if (!Table.TryGetValue(level, out text)) return result;
            int place = 0;
            foreach (Match m in Hint.Matches(text))
            {
                place++;
                if (m.Groups[7].Length > 0 && !flies) continue;
                string from = m.Groups[5].Value;
                bool door = from[0] == '@';
                int dx = Number(door ? from.Substring(1) : from.Replace("+", "")), dy = Number(m.Groups[6].Value);
                for (int y = Number(m.Groups[3].Value); y <= Number(m.Groups[4].Value) + 1 - size; y++)
                    for (int x = Number(m.Groups[1].Value); x <= Number(m.Groups[2].Value) + 1 - size; x++)
                        result.Add(new Arrival { X = x, Y = y, FromX = door ? dx : x + dx, FromY = door ? dy : y + dy, Place = place, Flown = m.Groups[7].Length > 0 });
            }
            return result;
        }

        private static int Number(string text) { return int.Parse(text, CultureInfo.InvariantCulture); }
    }
}
