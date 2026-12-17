using System;
using System.Collections.Generic;
using ArrowQuest.Generation;
using ArrowQuest.Puzzle;
using ArrowQuest.Util;

namespace ArrowQuest.Progression
{
    /// <summary>
    /// Builds the 999 level configurations: 10 worlds (biomes) of 100 levels, the last has 99.
    /// Every 10 levels form an "area" with its own environment (a variant of the world's biome),
    /// so a new 3D environment unlocks every 10 levels and a new biome every 100.
    /// Levels 1-3 are hand-authored tutorial boards; the rest come from the seeded generator
    /// with parameters that ramp smoothly inside each difficulty tier:
    ///   1-10 Tutorial, 11-60 Easy, 61-200 Medium, 201-500 Advanced, 501-999 Expert.
    /// Boards are generated lazily (and cached) by LevelRepository, so 999 levels cost nothing at startup.
    /// The same catalog is used by the game, the editor validation menu and the tests.
    /// </summary>
    public static class LevelCatalog
    {
        public const int TotalLevels = 999;
        public const int WorldCount = 10;
        public const int LevelsPerWorld = 100;
        /// <summary>Levels per area (one environment and one screen of the adventure map).</summary>
        public const int LevelsPerStage = 10;
        public const int AreaCount = (TotalLevels + LevelsPerStage - 1) / LevelsPerStage;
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
            if (level <= 60) return DifficultyTier.Easy;
            if (level <= 200) return DifficultyTier.Medium;
            if (level <= 500) return DifficultyTier.Advanced;
            return DifficultyTier.Expert;
        }

        public static int WorldOf(int level) => Math.Min(WorldCount - 1, (Math.Max(1, level) - 1) / LevelsPerWorld);
        public static int FirstLevelOfWorld(int world) => world * LevelsPerWorld + 1;
        public static int LastLevelOfWorld(int world) => Math.Min(TotalLevels, (world + 1) * LevelsPerWorld);
        public static int LevelsInWorld(int world) => LastLevelOfWorld(world) - FirstLevelOfWorld(world) + 1;

        /// <summary>Number of map stages in a world (10 for a 200-level world).</summary>
        public static int StagesInWorld(int world) => (LevelsInWorld(world) + LevelsPerStage - 1) / LevelsPerStage;
        /// <summary>0-based stage of a level inside its world.</summary>
        public static int StageOf(int level) => (level - FirstLevelOfWorld(WorldOf(level))) / LevelsPerStage;
        public static int FirstLevelOfStage(int world, int stage) => FirstLevelOfWorld(world) + stage * LevelsPerStage;
        public static int LastLevelOfStage(int world, int stage) => Math.Min(LastLevelOfWorld(world), FirstLevelOfStage(world, stage) + LevelsPerStage - 1);

        /// <summary>Global 0-based area (environment) index of a level: a new one every 10 levels.</summary>
        public static int AreaOf(int level) => (Math.Max(1, level) - 1) / LevelsPerStage;
        public static int AreaIndex(int world, int stage) => (FirstLevelOfStage(world, stage) - 1) / LevelsPerStage;
        public static int FirstLevelOfArea(int area) => area * LevelsPerStage + 1;
        /// <summary>True when this level is the first of a new area (levels 11, 21, 31...).</summary>
        public static bool StartsArea(int level) => level > 1 && (level - 1) % LevelsPerStage == 0;

        private static (int lo, int hi) TierRange(DifficultyTier t)
        {
            switch (t)
            {
                case DifficultyTier.Tutorial: return (1, 10);
                case DifficultyTier.Easy: return (11, 60);
                case DifficultyTier.Medium: return (61, 200);
                case DifficultyTier.Advanced: return (201, 500);
                default: return (501, TotalLevels);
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
                IndexInWorld = n - FirstLevelOfWorld(WorldOf(n)) + 1,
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
