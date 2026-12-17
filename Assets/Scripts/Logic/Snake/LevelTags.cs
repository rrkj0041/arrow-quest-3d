using System;

namespace ArrowQuest.Snake
{
    /// <summary>Special levels: harder boards that pay bigger rewards.</summary>
    public enum LevelTag { None, Hard, SuperHard, Extreme, SuperExtreme, Boss }

    /// <summary>
    /// Which levels are special, and what that changes. Inside every 10-level area:
    /// level x3 is Hard, x6 Super Hard, x8 Extreme and x0 the area's Boss; every 50th level
    /// is Super Extreme instead of a Boss. The first area only has its Boss, so new players
    /// learn the game first.
    /// </summary>
    public static class LevelTags
    {
        public static LevelTag Of(int level)
        {
            if (level < 1 || level > SnakeConfig.MaxLevel) return LevelTag.None;
            if (level % 50 == 0) return LevelTag.SuperExtreme;
            if (level % 10 == 0) return LevelTag.Boss;
            int pos = (level - 1) % 10 + 1;
            if (pos == 3 && level >= 13) return LevelTag.Hard;
            if (pos == 6 && level >= 16) return LevelTag.SuperHard;
            if (pos == 8 && level >= 28) return LevelTag.Extreme;
            return LevelTag.None;
        }

        public static string Name(LevelTag t)
        {
            switch (t)
            {
                case LevelTag.Hard: return "Hard";
                case LevelTag.SuperHard: return "Super Hard";
                case LevelTag.Extreme: return "Extreme";
                case LevelTag.SuperExtreme: return "Super Extreme";
                case LevelTag.Boss: return "Boss Level";
                default: return "";
            }
        }

        /// <summary>Badge colour, 0xRRGGBB.</summary>
        public static uint Color(LevelTag t)
        {
            switch (t)
            {
                case LevelTag.Hard: return 0xFF922B;
                case LevelTag.SuperHard: return 0xE03131;
                case LevelTag.Extreme: return 0x9C36B5;
                case LevelTag.SuperExtreme: return 0xFCC419;
                case LevelTag.Boss: return 0xC2255C;
                default: return 0x339AF0;
            }
        }

        /// <summary>Multiplier on the level's first-clear coin reward.</summary>
        public static int CoinMultiplier(LevelTag t)
        {
            switch (t)
            {
                case LevelTag.Hard: return 2;
                case LevelTag.SuperHard: return 3;
                case LevelTag.Boss: return 4;
                case LevelTag.Extreme: return 5;
                case LevelTag.SuperExtreme: return 10;
                default: return 1;
            }
        }

        /// <summary>Gems for the first clear.</summary>
        public static int BonusGems(LevelTag t)
        {
            switch (t)
            {
                case LevelTag.SuperHard: return 1;
                case LevelTag.Boss: return 2;
                case LevelTag.Extreme: return 3;
                case LevelTag.SuperExtreme: return 5;
                default: return 0;
            }
        }

        /// <summary>Extra board cells per side. Smaller on early levels so the jump is fair.</summary>
        public static int BoardBonus(LevelTag t, int level)
        {
            int full;
            switch (t)
            {
                case LevelTag.Hard: full = 2; break;
                case LevelTag.SuperHard: full = 4; break;
                case LevelTag.Extreme: full = 4; break;
                case LevelTag.Boss: full = 6; break;
                case LevelTag.SuperExtreme: full = 8; break;
                default: return 0;
            }
            return Math.Min(full, 2 + level / 25);
        }

        /// <summary>Hearts for the level, or 0 to keep the tier's normal count.</summary>
        public static int Hearts(LevelTag t)
        {
            if (t == LevelTag.Extreme) return 2;
            if (t == LevelTag.SuperExtreme) return 1;
            return 0;
        }

        /// <summary>One line for the warning screen before the level.</summary>
        public static string Rules(LevelTag t)
        {
            switch (t)
            {
                case LevelTag.Hard: return "Bigger board.";
                case LevelTag.SuperHard: return "Bigger board with longer, twistier arrows.";
                case LevelTag.Extreme: return "Long arrows and only 2 hearts.";
                case LevelTag.Boss: return "The biggest board of this area.";
                case LevelTag.SuperExtreme: return "A giant board and just 1 heart.";
                default: return "";
            }
        }

        public static string RewardText(LevelTag t)
        {
            int g = BonusGems(t);
            string s = $"{CoinMultiplier(t)}x coins";
            if (g > 0) s += $" + {g} gem{(g == 1 ? "" : "s")}";
            if (t == LevelTag.SuperExtreme) s += " + a champion badge";
            return s;
        }
    }
}
