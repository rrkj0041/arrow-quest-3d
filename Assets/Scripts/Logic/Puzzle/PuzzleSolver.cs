using System.Collections.Generic;

namespace ArrowQuest.Puzzle
{
    public sealed class SolveResult
    {
        public bool Solved;
        /// <summary>True when the search hit its node budget (result unknown, treat as invalid).</summary>
        public bool Exhausted;
        /// <summary>Arrow ids to tap, in order.</summary>
        public List<int> Solution = new List<int>();
        public int MinMoves => Solved ? Solution.Count : -1;
        /// <summary>Removal "waves": how many rounds of simultaneously-free arrows are needed (difficulty metric).</summary>
        public int Depth;
        public int NodesExpanded;
    }

    /// <summary>
    /// Finds a solution for a board under the given rules.
    /// Removal-only rules (baseline): greedy is complete and optimal because removing an
    /// arrow only ever frees cells, so the board is solvable iff greedy clears it and the
    /// minimum move count equals the number of arrows.
    /// Other rules: breadth-first search over board states (shortest solution) with a budget.
    /// </summary>
    public static class PuzzleSolver
    {
        public const int DefaultNodeBudget = 200_000;

        public static SolveResult Solve(BoardState start, PuzzleRules rules, int nodeBudget = DefaultNodeBudget)
        {
            return rules.IsRemovalOnly ? SolveGreedy(start) : SolveBfs(start, rules, nodeBudget);
        }

        private static SolveResult SolveGreedy(BoardState start)
        {
            var result = new SolveResult();
            BoardState b = start.Clone();
            var wave = new List<int>();
            while (!b.IsCleared)
            {
                wave.Clear();
                foreach (int id in b.ActiveArrowIds())
                    if (ArrowCollisionSystem.Trace(b, id).Clear) wave.Add(id);
                if (wave.Count == 0) break; // deadlock: remaining arrows block each other or face ice
                result.Depth++;
                // Remove in ascending id order: deterministic solution for hints and tests.
                foreach (int id in wave)
                {
                    if (!ArrowCollisionSystem.Trace(b, id).Clear) continue;
                    b.RemoveArrow(id);
                    result.Solution.Add(id);
                    result.NodesExpanded++;
                }
            }
            result.Solved = b.IsCleared;
            if (!result.Solved) result.Solution.Clear();
            return result;
        }

        private sealed class Node
        {
            public BoardState Board;
            public Node Parent;
            public int Move;
        }

        private static SolveResult SolveBfs(BoardState start, PuzzleRules rules, int budget)
        {
            var result = new SolveResult();
            var visited = new HashSet<string> { start.Key() + IdSignature(start) };
            var queue = new Queue<Node>();
            queue.Enqueue(new Node { Board = start.Clone(), Move = -1 });
            while (queue.Count > 0)
            {
                Node n = queue.Dequeue();
                if (n.Board.IsCleared)
                {
                    result.Solved = true;
                    for (Node p = n; p.Parent != null; p = p.Parent) result.Solution.Insert(0, p.Move);
                    result.Depth = result.Solution.Count;
                    return result;
                }
                if (++result.NodesExpanded > budget)
                {
                    result.Exhausted = true;
                    return result;
                }
                foreach (int id in n.Board.ActiveArrowIds())
                {
                    MoveResult m = ArrowMovementSystem.Evaluate(n.Board, id, rules);
                    if (!m.ChangesBoard) continue;
                    BoardState next = n.Board.Clone();
                    ArrowMovementSystem.Apply(next, m);
                    string key = next.Key() + IdSignature(next);
                    if (!visited.Add(key)) continue;
                    queue.Enqueue(new Node { Board = next, Parent = n, Move = id });
                }
            }
            return result; // exhausted the state space without clearing: unsolvable
        }

        private static string IdSignature(BoardState b) => "|" + b.RemainingCount;

        /// <summary>A move that keeps the board solvable (for hints), or -1.</summary>
        public static int FindHint(BoardState board, PuzzleRules rules)
        {
            if (rules.IsRemovalOnly)
            {
                // Any free arrow is safe under removal-only rules.
                foreach (int id in board.ActiveArrowIds())
                    if (ArrowCollisionSystem.Trace(board, id).Clear) return id;
                return -1;
            }
            SolveResult r = Solve(board, rules);
            return r.Solved && r.Solution.Count > 0 ? r.Solution[0] : -1;
        }
    }
}
