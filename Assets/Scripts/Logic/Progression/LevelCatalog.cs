using System;
using System.Collections.Generic;
using ArrowQuest.Generation;
using ArrowQuest.Puzzle;
using ArrowQuest.Util;

namespace ArrowQuest.Progression
{
    /// <summary>
    /// Builds the 100 level configurations (5 worlds x 20). Levels 1-3 are hand-authored
    /// tutorial boards; the rest come from the seeded generator with parameters that ramp
    /// smoothly inside each difficulty tier:
    ///   1-10 Tutorial, 11-25 Easy, 26-50 Medium, 51-75 Advanced, 76-100 Expert.
    /// The same catalog is used by the game, the editor validation menu and the tests.
    /// </summary>
    public static class LevelCatalog
    {
        public const int LevelsPerWorld = 20;
        public const int WorldCount = 5;
        public const int TotalLevels = LevelsPerWorld * WorldCount;
        public const int SeedSalt = 0xA770;

        /// <summary>Tutorial layouts (top row first). Ids follow reading order.</summary>
        public static readonly string[] TutorialLayouts =
        {
            // Level 1: one blocked arrow, two free ones.
            ".../>^./.>.",
            // Level 2: a single dependency.
            ".v../>.^./..<./....",
            // Level 3: a six-arrow chain.
            "..../>>v./..v./.<<./....",
        };

        public static DifficultyTier TierFor(int level)
        {
            if (level <= 10) return DifficultyTier.Tutorial;
            if (level <= 25) return DifficultyTier.Easy;
            if (level <= 50) return DifficultyTier.Medium;
            if (level <= 75) return DifficultyTier.Advanced;
            return DifficultyTier.Expert;
        }

        public static int WorldOf(int level) => (Math.Max(1, level) - 1) / LevelsPerWorld;
        public static int FirstLevelOfWorld(int world) => world * LevelsPerWorld + 1;
        public static int LastLevelOfWorld(int world) => (world + 1) * LevelsPerWorld;

        private static (int lo, int hi) TierRange(DifficultyTier t)
        {
            switch (t)
            {
                case DifficultyTier.Tutorial: return (1, 10);
                case DifficultyTier.Easy: return (11, 25);
                case DifficultyTier.Medium: return (26, 50);
                case DifficultyTier.Advanced: return (51, 75);
                default: return (76, 100);
            }
        }

        private static int Lerp(int a, int b, double t) => (int)Math.Round(a + (b - a) * t);

        public static List<LevelDefinition> BuildAll(int count = TotalLevels)
        {
            var list = new List<LevelDefinition>(count);
            for (int n = 1; n <= count; n++) list.Add(Build(n));
            return list;
        }

        public static LevelDefinition Build(int n)
        {
            if (n < 1) throw new ArgumentOutOfRangeException(nameof(n));
            DifficultyTier tier = TierFor(Math.Min(n, TotalLevels));
            (int lo, int hi) = TierRange(tier);
            double t = hi > lo ? Math.Min(1.0, (n - lo) / (double)(hi - lo)) : 0.0;

            var def = new LevelDefinition
            {
                Number = n,
                WorldIndex = WorldOf(n),
                IndexInWorld = (n - 1) % LevelsPerWorld + 1,
                Tier = tier,
                IsTutorial = n <= 3
            };
            var g = new GeneratorSettings { Seed = DeterministicRandom.CombineSeed(n, SeedSalt), MaxAttempts = 40 };

            switch (tier)
            {
                case DifficultyTier.Tutorial:
                    g.Width = Lerp(4, 5, t); g.Height = Lerp(4, 6, t);
                    g.ArrowCount = Lerp(5, 11, t); g.ObstacleCount = n >= 8 ? 1 : 0;
                    g.BlockingBias = 0.35; g.MinDepth = 2;
                    def.ThreeStarSlack = 1; def.TwoStarSlack = 3;
                    def.CoinReward = 30; def.TwoStarBonus = 10; def.ThreeStarBonus = 20;
                    break;
                case DifficultyTier.Easy:
                    g.Width = Lerp(5, 6, t); g.Height = Lerp(6, 7, t);
                    g.ArrowCount = Lerp(11, 18, t); g.ObstacleCount = Lerp(1, 2, t);
                    g.BlockingBias = 0.5; g.MinDepth = 3;
                    def.ThreeStarSlack = 0; def.TwoStarSlack = 3;
                    def.CoinReward = 30; def.TwoStarBonus = 10; def.ThreeStarBonus = 20;
                    break;
                case DifficultyTier.Medium:
                    g.Width = Lerp(6, 7, t); g.Height = Lerp(7, 8, t);
                    g.ArrowCount = Lerp(18, 28, t); g.ObstacleCount = Lerp(2, 3, t);
                    g.BlockingBias = 0.62; g.MinDepth = 4;
                    def.ThreeStarSlack = 0; def.TwoStarSlack = 3;
                    def.CoinReward = 35; def.TwoStarBonus = 10; def.ThreeStarBonus = 20;
                    break;
                case DifficultyTier.Advanced:
                    g.Width = Lerp(7, 8, t); g.Height = Lerp(8, 9, t);
                    g.ArrowCount = Lerp(28, 40, t); g.ObstacleCount = Lerp(3, 4, t);
                    g.BlockingBias = 0.72; g.MinDepth = 5;
                    def.ThreeStarSlack = 0; def.TwoStarSlack = 3;
                    def.CoinReward = 40; def.TwoStarBonus = 15; def.ThreeStarBonus = 25;
                    break;
                default:
                    g.Width = Lerp(8, 9, t); g.Height = Lerp(9, 10, t);
                    g.ArrowCount = Lerp(40, 54, t); g.ObstacleCount = Lerp(4, 6, t);
                    g.BlockingBias = 0.8; g.MinDepth = 6;
                    def.ThreeStarSlack = 0; def.TwoStarSlack = 2;
                    def.CoinReward = 50; def.TwoStarBonus = 15; def.ThreeStarBonus = 30;
                    break;
            }

            if (n <= TutorialLayouts.Length)
            {
                def.Layout = TutorialLayouts[n - 1];
                BoardState b = BoardState.Parse(def.Layout);
                g.Width = b.Width; g.Height = b.Height; g.ArrowCount = b.ArrowCount; g.ObstacleCount = 0;
                def.ThreeStarSlack = n == 1 ? 1 : 0; // level 1's tutorial asks for one blocked tap
            }
            def.Generator = g;

            // Move limits start in the Medium tier: optimum + a margin that shrinks with difficulty.
            int arrows = g.ArrowCount;
            switch (tier)
            {
                case DifficultyTier.Medium: def.MoveLimitSlack = Math.Max(5, arrows / 2); break;
                case DifficultyTier.Advanced: def.MoveLimitSlack = Math.Max(5, arrows / 3); break;
                case DifficultyTier.Expert: def.MoveLimitSlack = Math.Max(5, arrows / 4); break;
                default: def.MoveLimitSlack = 0; break;
            }
            return def;
        }

        /// <summary>The daily challenge for a calendar date: a Medium/Advanced board seeded by the date.</summary>
        public static LevelDefinition BuildDaily(int year, int month, int day)
        {
            int seed = DeterministicRandom.CombineSeed(year, month, day, 0xDA11);
            var rng = new DeterministicRandom(seed);
            var g = new GeneratorSettings
            {
                Width = 7,
                Height = 8,
                ArrowCount = 26 + rng.Next(0, 8),
                ObstacleCount = 2 + rng.Next(0, 3),
                BlockingBias = 0.7,
                MinDepth = 5,
                Seed = seed,
                MaxAttempts = 40
            };
            return new LevelDefinition
            {
                Number = 0,
                WorldIndex = -1,
                Tier = DifficultyTier.Daily,
                Generator = g,
                MoveLimitSlack = 8,
                ThreeStarSlack = 0,
                TwoStarSlack = 3,
                CoinReward = 0, // paid through the daily-challenge reward instead
                TwoStarBonus = 0,
                ThreeStarBonus = 0
            };
        }
    }
}
