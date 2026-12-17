using System.Collections.Generic;

namespace ArrowQuest.Puzzle
{
    public sealed class ValidationReport
    {
        public bool IsValid => Errors.Count == 0;
        public readonly List<string> Errors = new List<string>();
        public int MinMoves = -1;
        public int Depth;
        public int InitiallyFree;

        public override string ToString() => IsValid
            ? $"valid (min {MinMoves} moves, depth {Depth}, {InitiallyFree} free at start)"
            : "INVALID: " + string.Join("; ", Errors);
    }

    /// <summary>
    /// Gatekeeper for every puzzle the player can see. A board is accepted only if it has
    /// arrows, at least one legal first move, no arrow that can never leave (pointing into
    /// ice), and a solver-proven solution under the active rules.
    /// </summary>
    public static class PuzzleValidator
    {
        public static ValidationReport Validate(BoardState board, PuzzleRules rules, int maxSize = 12)
        {
            var report = new ValidationReport();
            if (board == null)
            {
                report.Errors.Add("board is null");
                return report;
            }
            if (board.Width > maxSize || board.Height > maxSize) report.Errors.Add($"board larger than {maxSize}x{maxSize}");
            if (board.RemainingCount == 0) report.Errors.Add("no arrows");

            foreach (int id in board.ActiveArrowIds())
            {
                ArrowData a = board.GetArrow(id);
                if (ArrowCollisionSystem.Trace(board, id).Clear) report.InitiallyFree++;
                if (rules.IsRemovalOnly && !ArrowCollisionSystem.PathFreeOfObstacles(board, a.X, a.Y, a.Direction))
                    report.Errors.Add($"arrow {a} points into an ice block and can never exit");
            }
            if (board.RemainingCount > 0 && report.InitiallyFree == 0 && rules.IsRemovalOnly)
                report.Errors.Add("no arrow can move at the start");

            if (report.Errors.Count == 0)
            {
                SolveResult s = PuzzleSolver.Solve(board, rules);
                if (s.Exhausted) report.Errors.Add("solver budget exhausted (cannot prove solvable)");
                else if (!s.Solved) report.Errors.Add("unsolvable");
                else
                {
                    report.MinMoves = s.MinMoves;
                    report.Depth = s.Depth;
                }
            }
            return report;
        }
    }
}
