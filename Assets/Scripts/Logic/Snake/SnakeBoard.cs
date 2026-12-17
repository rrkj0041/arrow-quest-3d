using System;
using System.Collections.Generic;

namespace ArrowQuest.Snake
{
    public enum SnakeTapResult { Ignored, Removed, Blocked, Erased }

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

        public SnakePiece Get(int id) => _live.TryGetValue(id, out SnakePiece p) ? p : null;
        public bool IsLive(int id) => _live.ContainsKey(id);
        public int IdAt(int r, int c) => r >= 0 && c >= 0 && r < N && c < N ? _grid[r, c] : 0;

        /// <summary>First arrow in front of this arrow's head, and how many free cells lie before it.</summary>
        public (int id, int steps)? Blocker(SnakePiece p)
        {
            int dr = SnakeGenerator.Dirs[(int)p.Dir][0], dc = SnakeGenerator.Dirs[(int)p.Dir][1];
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

        public void AddHeart()
        {
            Hearts++;
            if (Hearts > MaxHearts) MaxHearts = Hearts;
        }

        /// <summary>1 to 3 stars from the hearts kept (Slinqo rule).</summary>
        public int Stars => Math.Max(1, (int)Math.Round(Hearts / (double)Math.Max(1, MaxHearts) * 3));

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
