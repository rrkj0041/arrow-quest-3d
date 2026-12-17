using System;
using ArrowQuest.Generation;
using ArrowQuest.Puzzle;

namespace ArrowQuest.Progression
{
    public enum DifficultyTier
    {
        Tutorial,
        Easy,
        Medium,
        Advanced,
        Expert,
        Daily
    }

    /// <summary>
    /// Configuration of one level: board source (hand-authored layout or generator settings),
    /// move limit, star thresholds and rewards. Boards are produced on demand by
    /// <see cref="CreateBoard"/> and are always validated.
    /// </summary>
    [Serializable]
    public sealed class LevelDefinition
    {
        public int Number;           // 1-based global level number
        public int WorldIndex;       // 0-based
        public int IndexInWorld;     // 1-based
        public DifficultyTier Tier;
        public bool IsTutorial;

        /// <summary>Hand-authored layout (top row first, see BoardState.Parse). Empty = generated.</summary>
        public string Layout = "";
        public GeneratorSettings Generator = new GeneratorSettings();

        /// <summary>Extra moves allowed over the optimum. 0 = no move limit.</summary>
        public int MoveLimitSlack;
        /// <summary>Extra moves over the optimum still worth 3 / 2 stars.</summary>
        public int ThreeStarSlack;
        public int TwoStarSlack = 2;

        public int CoinReward = 30;
        public int TwoStarBonus = 10;
        public int ThreeStarBonus = 20;

        public bool HasMoveLimit => MoveLimitSlack > 0;

        /// <summary>Move limit for a board whose optimal solution takes <paramref name="minMoves"/> moves (0 = none).</summary>
        public int MoveLimitFor(int minMoves) => HasMoveLimit ? minMoves + MoveLimitSlack : 0;

        /// <summary>Builds a fresh copy of the level's starting board.</summary>
        public BoardState CreateBoard(PuzzleRules rules = null)
        {
            if (!string.IsNullOrEmpty(Layout)) return BoardState.Parse(Layout);
            return PuzzleGenerator.Generate(Generator, rules).Board;
        }

        public static string Objective(int arrowCount, int moveLimit) => moveLimit > 0
            ? $"Clear all {arrowCount} arrows in {moveLimit} moves"
            : $"Clear all {arrowCount} arrows";

        public override string ToString() => $"Level {Number} ({Tier}) {(string.IsNullOrEmpty(Layout) ? Generator.ToString() : "hand-authored")}";
    }
}
