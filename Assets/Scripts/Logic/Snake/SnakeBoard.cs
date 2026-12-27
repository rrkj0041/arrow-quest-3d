using System;
using System.Collections.Generic;

namespace ArrowQuest.Snake
{
    public enum SnakeTapResult { Ignored, Removed, Blocked, Erased }

    /// <summary>Result of <see cref="SnakeBoard.PathOf"/>.</summary>
    public sealed class SnakePath
    {
        public readonly List<(int r, int c)> Cells = new List<(int r, int c)>();
        public readonly List<int> Blockers = new List<int>();
        public bool Clear => Blockers.Count == 0;
    }

    /// <summary>
    /// Live state of one snake board: which arrows are left, blocking checks, hearts and the
    /// level's power-ups (Hint shows a free arrow, Auto removes one, Eraser removes any arrow).
    /// Pure C#, so it is unit-tested without Unity.
    /// </summary>
    public sealed class SnakeBoard
    {
        public readonly SnakeLevel Level;
        public readonly int N;
        private readonly int[,] _grid;
        private readonly Dictionary<int, SnakePiece> _live = new Dictionary<int, SnakePiece>();
        private readonly List<int> _removed = new List<int>();

        public int Hearts { get; private set; }
        public int MaxHearts { get; private set; }
        public int Mistakes { get; private set; }
        public int Taps { get; private set; }
        public bool EraserArmed { get; set; }

        public IReadOnlyCollection<int> LiveIds => _live.Keys;
        public IReadOnlyList<int> Removed => _removed;
        public int Remaining => _live.Count;
        public int Total => Level.Pieces.Count;
        public bool Won => _live.Count == 0;
        public bool Lost => Hearts <= 0 && _live.Count > 0;

        public SnakeBoard(SnakeLevel level, int bonusHearts = 0)
        {
            Level = level ?? throw new ArgumentNullException(nameof(level));
            N = level.N;
            _grid = new int[N, N];
            foreach (SnakePiece p in level.Pieces)
            {
                _live[p.Id] = p;
                foreach (var c in p.Cells) _grid[c.r, c.c] = p.Id;
            }
            MaxHearts = Hearts = level.Config.Hearts + Math.Max(0, bonusHearts);
        }

        private readonly Dictionary<int, SnakeDir> _turned = new Dictionary<int, SnakeDir>();

        /// <summary>Where an arrow points now (the Rotate booster can turn it; the level data is never changed).</summary>
        public SnakeDir DirOf(SnakePiece p) => _turned.TryGetValue(p.Id, out SnakeDir d) ? d : p.Dir;
        public SnakeDir DirOf(int id) => _live.TryGetValue(id, out SnakePiece p) ? DirOf(p) : SnakeDir.Up;

        /// <summary>
        /// Rotate booster: turns the arrow clockwise to the first direction with a clear path that
        /// does not point back into its own body. Returns false (nothing changes) if no such direction.
        /// </summary>
        public bool Rotate(int id, out SnakeDir newDir)
        {
            newDir = SnakeDir.Up;
            if (!_live.TryGetValue(id, out SnakePiece p) || Won || Lost) return false;
            SnakeDir start = DirOf(p);
            var h = p.Head;
            for (int k = 1; k <= 3; k++)
            {
                var d = (SnakeDir)(((int)start + k) % 4);
                int dr = SnakeGenerator.Dirs[(int)d][0], dc = SnakeGenerator.Dirs[(int)d][1];
                bool selfAhead = false;
                for (int rr = h.r + dr, cc = h.c + dc; rr >= 0 && cc >= 0 && rr < N && cc < N; rr += dr, cc += dc)
                    if (_grid[rr, cc] == p.Id) { selfAhead = true; break; }
                if (selfAhead) continue; // would run back through its own body
                _turned[id] = d;
                if (Blocker(p) == null) { newDir = d; return true; }
            }
            if (start == p.Dir) _turned.Remove(id); else _turned[id] = start;
            return false;
        }

        public SnakePiece Get(int id) => _live.TryGetValue(id, out SnakePiece p) ? p : null;
        public bool IsLive(int id) => _live.ContainsKey(id);
        public int IdAt(int r, int c) => r >= 0 && c >= 0 && r < N && c < N ? _grid[r, c] : 0;

        /// <summary>First arrow in front of this arrow's head, and how many free cells lie before it.</summary>
        public (int id, int steps)? Blocker(SnakePiece p)
        {
            int dr = SnakeGenerator.Dirs[(int)DirOf(p)][0], dc = SnakeGenerator.Dirs[(int)DirOf(p)][1];
            var h = p.Head;
            int rr = h.r + dr, cc = h.c + dc, steps = 0;
            while (rr >= 0 && cc >= 0 && rr < N && cc < N)
            {
                int q = _grid[rr, cc];
                if (q != 0 && q != p.Id) return (q, steps);
                steps++; rr += dr; cc += dc;
            }
            return null;
        }

        /// <summary>
        /// The straight line an arrow would travel (cells from just past its head to the board
        /// edge) and every arrow on that line, nearest first. Used by the long-press path preview.
        /// </summary>
        public SnakePath PathOf(int id)
        {
            var path = new SnakePath();
            if (!_live.TryGetValue(id, out SnakePiece p)) return path;
            int dr = SnakeGenerator.Dirs[(int)DirOf(p)][0], dc = SnakeGenerator.Dirs[(int)DirOf(p)][1];
            var h = p.Head;
            for (int rr = h.r + dr, cc = h.c + dc; rr >= 0 && cc >= 0 && rr < N && cc < N; rr += dr, cc += dc)
            {
                path.Cells.Add((rr, cc));
                int q = _grid[rr, cc];
                if (q != 0 && q != p.Id && !path.Blockers.Contains(q)) path.Blockers.Add(q);
            }
            return path;
        }

        public bool IsFree(int id) => _live.TryGetValue(id, out SnakePiece p) && Blocker(p) == null;

        public List<int> FreeIds()
        {
            var l = new List<int>();
            foreach (KeyValuePair<int, SnakePiece> kv in _live) if (Blocker(kv.Value) == null) l.Add(kv.Key);
            l.Sort();
            return l;
        }

        /// <summary>Tap an arrow: a free arrow leaves; a blocked one bounces and costs a heart.</summary>
        public SnakeTapResult Tap(int id, out (int id, int steps)? blocker)
        {
            blocker = null;
            if (!_live.TryGetValue(id, out SnakePiece p) || Lost) return SnakeTapResult.Ignored;
            Taps++;
            if (EraserArmed)
            {
                EraserArmed = false;
                Remove(p);
                return SnakeTapResult.Erased;
            }
            blocker = Blocker(p);
            if (blocker == null) { Remove(p); return SnakeTapResult.Removed; }
            Hearts--;
            Mistakes++;
            return SnakeTapResult.Blocked;
        }

        /// <summary>Removes an arrow without a check (Auto power-up / resume).</summary>
        public void ForceRemove(int id)
        {
            if (_live.TryGetValue(id, out SnakePiece p)) Remove(p);
        }

        private void Remove(SnakePiece p)
        {
            foreach (var c in p.Cells) _grid[c.r, c.c] = 0;
            _live.Remove(p.Id);
            _removed.Add(p.Id);
        }

        /// <summary>Hearts bought back after a wrong tap (they keep you playing but do not add stars).</summary>
        public int BoughtBack { get; private set; }

        /// <summary>True when a wrong tap's heart can be bought back right now.</summary>
        public bool CanBuyBack => !Won && !Lost && Hearts > 0 && Hearts < MaxHearts && Mistakes > BoughtBack;

        public bool BuyBackHeart()
        {
            if (!CanBuyBack) return false;
            Hearts++;
            BoughtBack++;
            return true;
        }

        public void RefillHearts()
        {
            if (Hearts < MaxHearts) Hearts = MaxHearts;
            BoughtBack = Mistakes; // a refill keeps you playing but earns no stars for those mistakes
        }

        public void AddHeart()
        {
            Hearts++;
            if (Hearts > MaxHearts) MaxHearts = Hearts;
        }

        /// <summary>1 to 3 stars from the hearts kept (Slinqo rule).</summary>
        public int Stars => Math.Max(1, (int)Math.Round(Math.Max(0, Hearts - BoughtBack) / (double)Math.Max(1, MaxHearts) * 3));

        /// <summary>True when repeatedly removing free arrows clears the whole board.</summary>
        public static bool Solvable(SnakeLevel level)
        {
            var b = new SnakeBoard(level, 100);
            bool moved = true;
            while (moved && b.Remaining > 0)
            {
                moved = false;
                foreach (int id in b.FreeIds()) { b.ForceRemove(id); moved = true; }
            }
            return b.Remaining == 0;
        }
    }
}
