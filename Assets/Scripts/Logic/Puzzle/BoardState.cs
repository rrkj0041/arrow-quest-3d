using System;
using System.Collections.Generic;
using System.Text;

namespace ArrowQuest.Puzzle
{
    /// <summary>
    /// The complete, copyable state of a puzzle board: grid size, obstacle cells and every
    /// arrow (with a removed flag). Pure data with an occupancy grid for O(1) lookups.
    /// Arrow ids are stable indices into <see cref="Arrows"/>, so undo snapshots and views
    /// can refer to arrows by id.
    /// </summary>
    public sealed class BoardState
    {
        public const int Empty = -1;
        public const int Obstacle = -2;

        public readonly int Width;
        public readonly int Height;
        private readonly int[] _cells;
        private readonly ArrowData[] _arrows;
        private readonly bool[] _removed;
        private int _remaining;

        public int ArrowCount => _arrows.Length;
        public int RemainingCount => _remaining;
        public bool IsCleared => _remaining == 0;

        public BoardState(int width, int height, IList<ArrowData> arrows, IList<CellPos> obstacles = null)
        {
            if (width < 1 || height < 1) throw new ArgumentException("Board must be at least 1x1");
            Width = width;
            Height = height;
            _cells = new int[width * height];
            for (int i = 0; i < _cells.Length; i++) _cells[i] = Empty;

            if (obstacles != null)
            {
                foreach (CellPos o in obstacles)
                {
                    if (!IsInside(o.X, o.Y)) throw new ArgumentException("Obstacle outside board: " + o);
                    _cells[Index(o.X, o.Y)] = Obstacle;
                }
            }

            int n = arrows?.Count ?? 0;
            _arrows = new ArrowData[n];
            _removed = new bool[n];
            for (int i = 0; i < n; i++)
            {
                ArrowData a = arrows[i];
                a.Id = i; // ids are always dense indices
                if (!IsInside(a.X, a.Y)) throw new ArgumentException("Arrow outside board: " + a);
                int idx = Index(a.X, a.Y);
                if (_cells[idx] != Empty) throw new ArgumentException("Cell already occupied: " + a);
                _cells[idx] = i;
                _arrows[i] = a;
            }
            _remaining = n;
        }

        private BoardState(BoardState src)
        {
            Width = src.Width;
            Height = src.Height;
            _cells = (int[])src._cells.Clone();
            _arrows = (ArrowData[])src._arrows.Clone();
            _removed = (bool[])src._removed.Clone();
            _remaining = src._remaining;
        }

        public BoardState Clone() => new BoardState(this);

        public bool IsInside(int x, int y) => x >= 0 && y >= 0 && x < Width && y < Height;
        private int Index(int x, int y) => y * Width + x;

        /// <summary>Empty, Obstacle or an arrow id.</summary>
        public int GetCell(int x, int y) => _cells[Index(x, y)];
        public bool IsObstacle(int x, int y) => _cells[Index(x, y)] == Obstacle;

        public ArrowData GetArrow(int id) => _arrows[id];
        public bool IsRemoved(int id) => _removed[id];
        public bool IsActive(int id) => id >= 0 && id < _arrows.Length && !_removed[id];

        public IEnumerable<int> ActiveArrowIds()
        {
            for (int i = 0; i < _arrows.Length; i++)
                if (!_removed[i]) yield return i;
        }

        public List<CellPos> Obstacles()
        {
            var list = new List<CellPos>();
            for (int y = 0; y < Height; y++)
                for (int x = 0; x < Width; x++)
                    if (_cells[Index(x, y)] == Obstacle) list.Add(new CellPos(x, y));
            return list;
        }

        // ------------------------------------------------------------------ Mutations (used by ArrowMovementSystem)
        internal void RemoveArrow(int id)
        {
            if (_removed[id]) return;
            ArrowData a = _arrows[id];
            _cells[Index(a.X, a.Y)] = Empty;
            _removed[id] = true;
            _remaining--;
        }

        internal void MoveArrow(int id, int toX, int toY)
        {
            ArrowData a = _arrows[id];
            _cells[Index(a.X, a.Y)] = Empty;
            a.X = toX;
            a.Y = toY;
            _arrows[id] = a;
            _cells[Index(toX, toY)] = id;
        }

        // ------------------------------------------------------------------ Identity
        /// <summary>Canonical key of the live configuration (for solver visited sets and tests).</summary>
        public string Key()
        {
            var sb = new StringBuilder(_cells.Length + 4);
            for (int i = 0; i < _cells.Length; i++)
            {
                int c = _cells[i];
                if (c == Empty) sb.Append('.');
                else if (c == Obstacle) sb.Append('#');
                else sb.Append(_arrows[c].Direction.ToChar());
            }
            return sb.ToString();
        }

        /// <summary>Human readable layout, top row first. Same format accepted by <see cref="Parse"/>.</summary>
        public override string ToString()
        {
            var sb = new StringBuilder();
            for (int y = Height - 1; y >= 0; y--)
            {
                for (int x = 0; x < Width; x++)
                {
                    int c = _cells[Index(x, y)];
                    sb.Append(c == Empty ? '.' : c == Obstacle ? '#' : _arrows[c].Direction.ToChar());
                }
                if (y > 0) sb.Append('\n');
            }
            return sb.ToString();
        }

        /// <summary>
        /// Builds a board from rows of characters, TOP row first:
        /// '^' '&gt;' 'v' '&lt;' arrows, '#' obstacle (ice block), '.' empty.
        /// Rows may be separated by '/' or newlines.
        /// </summary>
        public static BoardState Parse(string layout)
        {
            if (string.IsNullOrEmpty(layout)) throw new ArgumentException("Empty layout");
            string[] rows = layout.Replace("\r", "").Split(new[] { '/', '\n' }, StringSplitOptions.RemoveEmptyEntries);
            int h = rows.Length;
            int w = rows[0].Trim().Length;
            var arrows = new List<ArrowData>();
            var obstacles = new List<CellPos>();
            for (int r = 0; r < h; r++)
            {
                string row = rows[r].Trim();
                if (row.Length != w) throw new ArgumentException("All rows must have the same length");
                int y = h - 1 - r;
                for (int x = 0; x < w; x++)
                {
                    char c = row[x];
                    if (c == '.') continue;
                    if (c == '#') { obstacles.Add(new CellPos(x, y)); continue; }
                    if (!ArrowDirectionUtil.TryFromChar(c, out ArrowDirection d)) throw new ArgumentException("Bad layout char: " + c);
                    arrows.Add(new ArrowData(arrows.Count, x, y, d, (x * 3 + y * 5) % 6));
                }
            }
            return new BoardState(w, h, arrows, obstacles);
        }
    }
}
