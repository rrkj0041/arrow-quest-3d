using System;

namespace ArrowQuest.Progression
{
    /// <summary>Star thresholds for one played board (derived from its optimum and the level's slack).</summary>
    public struct StarThresholds
    {
        public int ThreeStarMoves;
        public int TwoStarMoves;

        public static StarThresholds For(LevelDefinition level, int minMoves)
        {
            int three = minMoves + Math.Max(0, level.ThreeStarSlack);
            int two = Math.Max(three + 1, minMoves + Math.Max(1, level.TwoStarSlack));
            return new StarThresholds { ThreeStarMoves = three, TwoStarMoves = two };
        }
    }

    /// <summary>
    /// Three-star rating from move efficiency: optimal play (every tap removes an arrow)
    /// earns three stars, a few wasted taps earn two, finishing at all earns one.
    /// An optional time bonus can lift a two-star result to three when the level was
    /// finished faster than <paramref name="parTimeSeconds"/> (disabled when 0).
    /// </summary>
    public static class StarRatingManager
    {
        public static int Calculate(int moves, StarThresholds t, float seconds = 0f, float parTimeSeconds = 0f)
        {
            if (moves <= 0) return 3;
            int stars = moves <= t.ThreeStarMoves ? 3 : moves <= t.TwoStarMoves ? 2 : 1;
            if (stars == 2 && parTimeSeconds > 0f && seconds > 0f && seconds <= parTimeSeconds && moves <= t.ThreeStarMoves + 1)
                stars = 3;
            return stars;
        }

        /// <summary>0..1 efficiency (optimum / used), shown on the victory screen.</summary>
        public static float Efficiency(int minMoves, int moves) => moves <= 0 ? 1f : Math.Min(1f, minMoves / (float)moves);
    }
}
