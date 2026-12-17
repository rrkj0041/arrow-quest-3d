namespace ArrowQuest.Puzzle
{
    public enum MoveOutcome
    {
        /// <summary>Tapped cell has no active arrow.</summary>
        Invalid,
        /// <summary>Path clear: the arrow left the board.</summary>
        Exited,
        /// <summary>Path blocked and the rules reject the move: board unchanged.</summary>
        Blocked,
        /// <summary>Path blocked but the rules let the arrow slide up to the blocker.</summary>
        Slid
    }

    /// <summary>Everything a view needs to animate a move, plus what is needed to undo it.</summary>
    public struct MoveResult
    {
        public MoveOutcome Outcome;
        public int ArrowId;
        public ArrowDirection Direction;
        public int FromX, FromY;
        /// <summary>Final cell for Slid; the first cell outside the board for Exited; From for Blocked.</summary>
        public int ToX, ToY;
        public PathTrace Path;

        public bool ChangesBoard => Outcome == MoveOutcome.Exited || Outcome == MoveOutcome.Slid;
    }

    /// <summary>
    /// Pure move resolution driven by <see cref="PuzzleRules"/>. Evaluate never mutates;
    /// Apply performs a previously evaluated move. Same input always gives the same result.
    /// </summary>
    public static class ArrowMovementSystem
    {
        public static MoveResult Evaluate(BoardState board, int arrowId, PuzzleRules rules)
        {
            var r = new MoveResult { Outcome = MoveOutcome.Invalid, ArrowId = arrowId };
            if (!board.IsActive(arrowId)) return r;

            ArrowData a = board.GetArrow(arrowId);
            r.Direction = a.Direction;
            r.FromX = a.X;
            r.FromY = a.Y;
            r.Path = ArrowCollisionSystem.Trace(board, arrowId);

            if (r.Path.Clear)
            {
                r.Outcome = MoveOutcome.Exited;
                r.ToX = r.Path.BlockerX; // first cell beyond the edge
                r.ToY = r.Path.BlockerY;
                return r;
            }

            if (rules.BlockedBehavior == BlockedMoveBehavior.SlideToBlocker && r.Path.FreeCells > 0)
            {
                r.Outcome = MoveOutcome.Slid;
                r.ToX = a.X + a.Direction.Dx() * r.Path.FreeCells;
                r.ToY = a.Y + a.Direction.Dy() * r.Path.FreeCells;
                return r;
            }

            r.Outcome = MoveOutcome.Blocked;
            r.ToX = a.X;
            r.ToY = a.Y;
            return r;
        }

        public static void Apply(BoardState board, MoveResult move)
        {
            switch (move.Outcome)
            {
                case MoveOutcome.Exited:
                    board.RemoveArrow(move.ArrowId);
                    break;
                case MoveOutcome.Slid:
                    board.MoveArrow(move.ArrowId, move.ToX, move.ToY);
                    break;
            }
        }

        /// <summary>Evaluate + Apply in one call. Returns the result.</summary>
        public static MoveResult Execute(BoardState board, int arrowId, PuzzleRules rules)
        {
            MoveResult m = Evaluate(board, arrowId, rules);
            Apply(board, m);
            return m;
        }
    }
}
