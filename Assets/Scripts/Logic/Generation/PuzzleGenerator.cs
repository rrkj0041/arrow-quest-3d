using System;
using System.Collections.Generic;
using ArrowQuest.Puzzle;
using ArrowQuest.Util;

namespace ArrowQuest.Generation
{
    [Serializable]
    public sealed class GeneratorSettings
    {
        public int Width = 5;
        public int Height = 5;
        public int ArrowCount = 8;
        public int ObstacleCount = 0;
        public int Seed = 1;
        /// <summary>0..1: how strongly new arrows are placed on the exit paths of earlier ones (more chains).</summary>
        public double BlockingBias = 0.5;
        /// <summary>Preferred minimum number of removal waves (difficulty). Best effort.</summary>
        public int MinDepth = 2;
        public int MaxAttempts = 40;

        public GeneratorSettings Clone() => (GeneratorSettings)MemberwiseClone();
        public override string ToString() => $"{Width}x{Height} arrows={ArrowCount} ice={ObstacleCount} seed={Seed} bias={BlockingBias:0.00} depth>={MinDepth}";
    }

    public sealed class GeneratedPuzzle
    {
        public BoardState Board;
        public ValidationReport Report;
        public int Attempt;
        /// <summary>The reverse-construction order reversed: a guaranteed valid solution (arrow ids).</summary>
        public List<int> ConstructionSolution = new List<int>();
    }

    /// <summary>
    /// Seeded, deterministic arrow-puzzle generator using REVERSE CONSTRUCTION:
    ///
    /// Picture the solved (empty) board and add arrows one at a time, as if playing the
    /// solution backwards. Each new arrow must have a clear path to the edge given the arrows
    /// already placed (those are removed AFTER it in the forward solution). New arrows may sit
    /// on the exit paths of earlier ones; that is what creates blocking chains. Because every
    /// arrow is placed only where its own path is clear, the reversed placement order is always
    /// a valid solution, so the result is solvable by construction. Every result is then checked
    /// again by <see cref="PuzzleValidator"/> before it is returned.
    ///
    /// Only <see cref="DeterministicRandom"/> is used, so the same settings produce the same
    /// board on every platform (Editor, WebGL, Android/IL2CPP).
    /// </summary>
    public static class PuzzleGenerator
    {
        public static GeneratedPuzzle Generate(GeneratorSettings s, PuzzleRules rules = null)
        {
            if (s == null) throw new ArgumentNullException(nameof(s));
            rules = rules ?? PuzzleRules.Baseline();
            int cells = s.Width * s.Height;
            int maxArrows = Math.Max(1, cells - s.ObstacleCount - 1);
            int target = Math.Max(1, Math.Min(s.ArrowCount, maxArrows));

            GeneratedPuzzle best = null;
            int bestScore = int.MinValue;
            for (int attempt = 0; attempt < Math.Max(1, s.MaxAttempts); attempt++)
            {
                var rng = new DeterministicRandom(DeterministicRandom.CombineSeed(s.Seed, attempt, s.Width, s.Height, target));
                GeneratedPuzzle p = TryBuild(s, target, rng);
                if (p == null) continue;
                p.Attempt = attempt;
                p.Report = PuzzleValidator.Validate(p.Board, rules);
                if (!p.Report.IsValid) continue; // never hand out an unproven board

                int placed = p.Board.ArrowCount;
                // Prefer full arrow count first, then reaching the depth target, then more depth.
                int score = (placed == target ? 1_000_000 : placed * 1000)
                            + (p.Report.Depth >= s.MinDepth ? 10_000 : 0)
                            + p.Report.Depth * 10 - p.Report.InitiallyFree;
                if (score > bestScore)
                {
                    best = p;
                    bestScore = score;
                }
                if (placed == target && p.Report.Depth >= s.MinDepth) break;
            }
            if (best == null) throw new InvalidOperationException("Generator could not build a valid puzzle for " + s);
            return best;
        }

        private static GeneratedPuzzle TryBuild(GeneratorSettings s, int target, DeterministicRandom rng)
        {
            int w = s.Width, h = s.Height;
            // 0 = empty, 1 = ice, 2 = arrow
            var grid = new int[w * h];
            var pathCount = new int[w * h]; // how many placed arrows must pass through this cell to exit

            // Ice blocks: avoid the outer ring on small boards so the board stays readable.
            var obstacles = new List<CellPos>();
            int guard = 0;
            while (obstacles.Count < s.ObstacleCount && guard++ < 500)
            {
                int x = rng.Next(0, w), y = rng.Next(0, h);
                bool inner = x > 0 && y > 0 && x < w - 1 && y < h - 1;
                if (!inner && (w > 4 && h > 4)) continue;
                if (grid[y * w + x] != 0) continue;
                grid[y * w + x] = 1;
                obstacles.Add(new CellPos(x, y));
            }

            var order = new List<ArrowData>(target);
            var candidates = new List<(int x, int y, ArrowDirection d, int blocks)>(w * h * 4);
            for (int k = 0; k < target; k++)
            {
                candidates.Clear();
                int maxBlocks = 0;
                for (int y = 0; y < h; y++)
                {
                    for (int x = 0; x < w; x++)
                    {
                        if (grid[y * w + x] != 0) continue;
                        foreach (ArrowDirection d in ArrowDirectionUtil.All)
                        {
                            if (!PathClear(grid, w, h, x, y, d)) continue;
                            int blocks = pathCount[y * w + x];
                            candidates.Add((x, y, d, blocks));
                            if (blocks > maxBlocks) maxBlocks = blocks;
                        }
                    }
                }
                if (candidates.Count == 0) break;

                (int x, int y, ArrowDirection d, int blocks) pick;
                if (maxBlocks > 0 && rng.NextDouble() < s.BlockingBias)
                {
                    // Weighted toward cells that block many already-placed arrows (deeper chains).
                    int total = 0;
                    foreach (var c in candidates) total += c.blocks;
                    int roll = rng.Next(0, total);
                    pick = candidates[0];
                    foreach (var c in candidates)
                    {
                        if (c.blocks == 0) continue;
                        if (roll < c.blocks) { pick = c; break; }
                        roll -= c.blocks;
                    }
                }
                else
                {
                    pick = candidates[rng.Next(0, candidates.Count)];
                }

                grid[pick.y * w + pick.x] = 2;
                order.Add(new ArrowData(order.Count, pick.x, pick.y, pick.d, rng.Next(0, 6)));
                // Mark this arrow's exit path.
                for (int cx = pick.x + pick.d.Dx(), cy = pick.y + pick.d.Dy(); cx >= 0 && cy >= 0 && cx < w && cy < h; cx += pick.d.Dx(), cy += pick.d.Dy())
                    pathCount[cy * w + cx]++;
            }
            if (order.Count == 0) return null;

            // Present arrows in reading order (top-left first) so ids do not leak the solution.
            var sorted = new List<int>();
            for (int i = 0; i < order.Count; i++) sorted.Add(i);
            sorted.Sort((a, b) =>
            {
                int c = order[b].Y.CompareTo(order[a].Y);
                return c != 0 ? c : order[a].X.CompareTo(order[b].X);
            });
            var arrows = new List<ArrowData>(order.Count);
            var newId = new int[order.Count];
            for (int i = 0; i < sorted.Count; i++)
            {
                newId[sorted[i]] = i;
                ArrowData a = order[sorted[i]];
                a.Id = i;
                arrows.Add(a);
            }

            var result = new GeneratedPuzzle { Board = new BoardState(w, h, arrows, obstacles) };
            for (int i = order.Count - 1; i >= 0; i--) result.ConstructionSolution.Add(newId[i]);
            return result;
        }

        private static bool PathClear(int[] grid, int w, int h, int x, int y, ArrowDirection d)
        {
            int dx = d.Dx(), dy = d.Dy();
            for (int cx = x + dx, cy = y + dy; cx >= 0 && cy >= 0 && cx < w && cy < h; cx += dx, cy += dy)
                if (grid[cy * w + cx] != 0) return false;
            return true;
        }
    }
}
