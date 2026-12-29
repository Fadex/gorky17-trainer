using System;

namespace Gorky17Trainer
{
    // One step of the difficulty slider: enemy health and damage, and the options a new run is made with.
    // Which weapons the loot includes is about variety, not difficulty, so it is not part of it.
    internal sealed class Difficulty
    {
        public string Name;
        public int Percent;                 // enemy health and damage
        public bool ShortStun, ShortFreeze; // enemies lose one turn, not two
        public int Strength, Reinforcements;
        public bool Bosses, Healing;
        public int Distraction, Lose, Extra, Armor;

        public const int Rounding = 5, Swapped = 100;
        public const int Usual = 4;         // the one the trainer suggests

        // Many values change together, so the steps are small. The last one is already close to impossible.
        // "Normal" leaves the game's own numbers alone. A new run there shuffles things without making them harder:
        // on average, strength 30 gives monsters as strong as the original ones, and half of those are immune to distraction.
        public static readonly Difficulty[] All =
        {
            new Difficulty { Name = "Very easy", Percent = -30, Healing = true, Strength = 10, Distraction = 40, Lose = 30, Armor = 25 },
            new Difficulty { Name = "Easy", Percent = -15, Healing = true, Strength = 20, Distraction = 45, Lose = 15, Armor = 25 },
            new Difficulty { Name = "Normal", Strength = 30, Distraction = 50, Armor = 25 },
            new Difficulty
            {
                Name = "Hard", Percent = 15, ShortStun = true, Strength = 30, Reinforcements = 15,
                Distraction = 58, Lose = 50, Extra = 1, Armor = 25
            },
            new Difficulty
            {
                Name = "Very hard", Percent = 30, ShortStun = true, Strength = 30, Reinforcements = 30, Bosses = true,
                Distraction = 66, Lose = 33, Extra = 1, Armor = 25
            },
            new Difficulty
            {
                Name = "Brutal", Percent = 40, ShortStun = true, ShortFreeze = true, Strength = 40, Reinforcements = 40, Bosses = true,
                Distraction = 70, Lose = 30, Extra = 1, Armor = 25
            },
            new Difficulty
            {
                Name = "Nightmare", Percent = 50, ShortStun = true, ShortFreeze = true, Strength = 50, Reinforcements = 50, Bosses = true,
                Distraction = 75, Lose = 25, Extra = 1, Armor = 30
            }
        };

        // The step closest to a percentage of enemy health
        public static int Nearest(int percent)
        {
            int best = 0;
            for (int i = 1; i < All.Length; i++)
                if (Math.Abs(All[i].Percent - percent) < Math.Abs(All[best].Percent - percent)) best = i;
            return best;
        }
    }
}
