using System;

namespace ArrowQuest.Puzzle
{
    /// <summary>What happens when the player taps an arrow whose path is not clear.</summary>
    public enum BlockedMoveBehavior
    {
        /// <summary>Baseline: the arrow bumps the blocker and returns to its cell. Board unchanged.</summary>
        Reject,
        /// <summary>Variant: the arrow slides forward and stops in the last free cell before the blocker.</summary>
        SlideToBlocker
    }

    /// <summary>
    /// Every tunable gameplay rule in one place. Movement code (ArrowMovementSystem) reads
    /// these settings instead of hard-coding behavior, so a different reference mechanic can
    /// be supported by changing rules, not by rewriting controllers or views.
    ///
    /// BASELINE RULES (documented in GAME_DESIGN_DOCUMENT.md):
    ///  1. Arrows sit on a grid, one per cell, pointing Up/Right/Down/Left.
    ///  2. Tapping an arrow makes it travel along its direction.
    ///  3. If every cell between it and the board edge is empty, it exits the board.
    ///  4. Otherwise the move is rejected (the arrow bumps and returns) and, by default,
    ///     the tap still counts as a move, which lowers the star rating.
    ///  5. Ice blocks (obstacles) never move and block arrows.
    ///  6. The level is won when every arrow has exited.
    ///  7. Optional move limit per level: running out of moves fails the level.
    /// </summary>
    [Serializable]
    public sealed class PuzzleRules
    {
        public BlockedMoveBehavior BlockedBehavior = BlockedMoveBehavior.Reject;

        /// <summary>A rejected tap still increments the move counter (it is a wasted move).</summary>
        public bool BlockedTapCountsAsMove = true;

        /// <summary>Undo also restores moves spent on rejected taps.</summary>
        public bool UndoRestoresWastedMoves = false;

        /// <summary>0 = unlimited. Otherwise the level fails when this many rejected taps happen.</summary>
        public int MaxMistakes = 0;

        /// <summary>
        /// True when the only state change is removing arrows. Removing an arrow can never
        /// block another one, so a board is solvable exactly when greedy removal clears it,
        /// and the minimum number of moves equals the arrow count.
        /// </summary>
        public bool IsRemovalOnly => BlockedBehavior == BlockedMoveBehavior.Reject;

        public static PuzzleRules Baseline() => new PuzzleRules();

        public PuzzleRules Clone() => (PuzzleRules)MemberwiseClone();
    }
}
