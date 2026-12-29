using System;
using System.Collections.Generic;

namespace ArrowQuest.Snake
{
    /// <summary>xorshift32 random in [0,1), identical sequence to Slinqo's rng().</summary>
    public sealed class SnakeRandom
    {
        private uint _s;
        public SnakeRandom(uint seed) { _s = seed == 0 ? 1u : seed; }
        public double Next()
        {
            _s ^= _s << 13; _s ^= _s >> 17; _s ^= _s << 5;
            return _s / 4294967296.0;
        }
        public void Shuffle<T>(IList<T> a)
        {
            for (int i = a.Count - 1; i > 0; i--) { int j = (int)Math.Floor(Next() * (i + 1)); T t = a[i]; a[i] = a[j]; a[j] = t; }
        }
    }

    public enum SnakeDir { Up, Right, Down, Left }

    /// <summary>One arrow: a path of cells from tail to head; it leaves the board in <see cref="Dir"/>.</summary>
    public sealed class SnakePiece
    {
        public int Id;
        public SnakeDir Dir;
        public List<(int r, int c)> Cells = new List<(int r, int c)>();
        public double Order;
        public bool Dead;
        public (int r, int c) Head => Cells[Cells.Count - 1];
    }

    /// <summary>A generated level: an n x n dot grid shaped like a picture, filled with arrows.</summary>
    public sealed class SnakeLevel
    {
        public int Level;
        public int N;
        public bool[,] Mask;
        public List<SnakePiece> Pieces;
        public string PictureName;
        public ShapeTest Picture;
        public int Flip;
        public SnakeConfig Config;

        public bool PictureAt(double x, double y) => Picture(Flip * x, y);
    }

    /// <summary>Per-level parameters: board size, arrow length, hearts and free power-ups by tier.</summary>
    public sealed class SnakeConfig
    {
        public static readonly string[] TierNames = { "Easy", "Medium", "Hard", "Expert", "Master", "Ultimate" };
        public static readonly int[] TierStart = { 1, 101, 301, 501, 701, 901 };

        public int N, Tier, MinLen, MaxLen, Hearts, Hints, Pulls, Erasers;
        public double RayW, Turn;
        public LevelTag Tag;
        public string TierName => TierNames[Tier];

        public const int MaxLevel = 999;
        public const int MinBoard = 10, MaxBoard = 48, SampleMaxBoard = 60;

        public static int TierOf(int level)
        {
            int t = 0;
            for (int i = 0; i < TierStart.Length; i++) if (level >= TierStart[i]) t = i;
            return t;
        }

        public static SnakeConfig For(int level) => For(level, LevelTags.Of(level));

        /// <summary>Config with a special-level tag applied (bigger board, longer arrows, fewer hearts).</summary>
        public static SnakeConfig For(int level, LevelTag tag)
        {
            SnakeConfig c = Base(level);
            c.Tag = tag;
            if (tag == LevelTag.None) return c;
            c.N = Math.Min(ShapeLibrary.UseObjectMasks ? SampleMaxBoard : MaxBoard, c.N + LevelTags.BoardBonus(tag, level));
            if (tag == LevelTag.SuperHard || tag == LevelTag.Extreme || tag == LevelTag.SuperExtreme)
            {
                c.MaxLen = Math.Min(48, c.MaxLen + 4);
                c.Turn = Math.Min(0.75, c.Turn + 0.1);
            }
            int hearts = LevelTags.Hearts(tag);
            if (hearts > 0) c.Hearts = hearts;
            return c;
        }

        private static SnakeConfig Base(int level)
        {
            int t = TierOf(level);
            double p = Math.Pow((Math.Max(1, level) - 1) / (double)(MaxLevel - 1), .55);
            int n = (int)Math.Round(MinBoard + (MaxBoard - MinBoard) * Math.Min(1, p));
            if (ShapeLibrary.UseObjectMasks && level > 3) n = Math.Min(SampleMaxBoard, (int)Math.Round(n * 1.5 + 4)); // sample: fuller, wider boards
            return new SnakeConfig
            {
                N = n,
                Tier = t,
                MinLen = 3,
                MaxLen = Math.Min(5 + level / 10, 40),
                RayW = .2 + .08 * t,
                Turn = .4 + .03 * t,
                Hearts = new[] { 3, 3, 3, 2, 2, 2 }[t],
                Hints = new[] { 5, 4, 3, 3, 2, 1 }[t],
                Pulls = new[] { 3, 2, 2, 1, 1, 0 }[t],
                Erasers = new[] { 2, 2, 1, 1, 1, 0 }[t]
            };
        }
    }

    /// <summary>
    /// Snake-arrow board generator (ported from Slinqo). Boards are built in an order where each
    /// new head has a clear path past everything already placed, so clearing them in reverse
    /// build order always works: every generated board is solvable.
    /// </summary>
    public static class SnakeGenerator
    {
        public static readonly int[][] Dirs = { new[] { -1, 0 }, new[] { 0, 1 }, new[] { 1, 0 }, new[] { 0, -1 } };

        private static bool Inb(int n, int r, int c) => r >= 0 && c >= 0 && r < n && c < n;

        public static uint Seed(long a, long b) => (uint)((ulong)(a + b) & 0xFFFFFFFFUL);

        public static (string name, ShapeTest test, int flip, bool[,] mask) MakeShape(int level, int n) => MakeShape(level, n, 0.12);

        /// <summary>
        /// Picture mask for a level. <paramref name="minFill"/> is the share of the board the picture
        /// must cover; special levels ask for a fuller picture so their big board is really packed.
        /// </summary>
        public static (string name, ShapeTest test, int flip, bool[,] mask) MakeShape(int level, int n, double minFill, string forced = null)
        {
            var R = new SnakeRandom(Seed(level * 7919L, 13));
            ShapeLibrary.Named[] shapes = ShapeLibrary.Shapes;
            var order = new List<int>(); for (int i = 0; i < shapes.Length; i++) order.Add(i);
            new SnakeRandom(Seed((level - 1) / shapes.Length * 31L, 7)).Shuffle(order);
            bool dense = minFill > 0.12;
            if (ShapeLibrary.UseObjectMasks && level > 3 && minFill < 0.32) minFill = 0.32; // sample: pictures fill the board well
            (string, ShapeTest, int, bool[,]) best = default;
            int bestCount = -1;
            for (int tries = 0; ; tries++)
            {
                ShapeLibrary.Named s;
                if (dense) s = tries == 0 ? shapes[order[(level - 1) % shapes.Length]] : shapes[(int)(R.Next() * shapes.Length) % shapes.Length];
                else if (tries > 3) s = ShapeLibrary.Blob(R);
                else if (level % 3 == 0 || tries > 0) s = ShapeLibrary.Family(R);
                else s = shapes[order[(level - 1) % shapes.Length]];
                if (level <= 3) s = shapes[new[] { 0, 2, 18 }[level - 1]]; // heart, star, diamond to start
                if (forced != null && tries == 0 && ShapeLibrary.TryObject(forced, out ShapeTest forcedTest)) s = new ShapeLibrary.Named(forced, forcedTest);
                int flip = R.Next() < .3 ? -1 : 1;
                if (ShapeLibrary.TryObject(s.Name, out ShapeTest objTest)) { s = new ShapeLibrary.Named(s.Name, objTest); flip = 1; }
                var m = new bool[n, n];
                int count = 0;
                for (int r = 0; r < n; r++)
                    for (int c = 0; c < n; c++)
                    {
                        m[r, c] = s.Test(flip * ((c + .5) / n * 2 - 1), (r + .5) / n * 2 - 1);
                        if (m[r, c]) count++;
                    }
                if (count > bestCount) { bestCount = count; best = (s.Name, s.Test, flip, m); }
                if (count >= Math.Max(24, n * n * minFill)) return (s.Name, s.Test, flip, m);
                if (dense && tries >= 24 && bestCount >= 24) return best; // fullest named picture found
            }
        }

        public static SnakeLevel Generate(int level) => Generate(level, LevelTags.Of(level));

        public static SnakeLevel Generate(int level, LevelTag tag)
        {
            SnakeConfig cfg = SnakeConfig.For(level, tag);
            var R = new SnakeRandom(Seed(level * 2654435761L, 4099));
            var (name, test, flip, m) = MakeShape(level, cfg.N, tag == LevelTag.None ? 0.12 : 0.42);
            return Build(level, cfg, R, name, test, flip, m);
        }

        /// <summary>Objects the Daily Challenge cycles through (one per day).</summary>
        public static readonly string[] DailyObjects =
        {
            "Apple", "Hammer", "Banana", "Carrot", "Pear", "Cherries", "Mushroom", "Donut", "Pumpkin", "Cupcake", "Ice cream", "Gift", "Balloon", "Crown",
            "Key", "Cup", "Bell", "Star", "Gem", "Trophy", "Light bulb", "Heart", "Diamond", "Tree", "House", "Acorn", "Cat", "Bear", "Snail", "Butterfly",
            "Rocket", "Fish", "Lighthouse", "Sailboat", "Flower", "Anchor", "Moon", "Umbrella", "Guitar", "Cactus"
        };

        /// <summary>Daily Challenge board: one big object (cut from its outline), sized like a normal level of number <paramref name="boardLevel"/>.</summary>
        public static SnakeLevel GenerateDaily(int boardLevel, string objectName)
        {
            SnakeConfig cfg = SnakeConfig.For(boardLevel, LevelTag.None);
            var R = new SnakeRandom(Seed(boardLevel * 2654435761L, 4099));
            var (name, test, flip, m) = MakeShape(boardLevel, cfg.N, 0.32, objectName);
            return Build(boardLevel, cfg, R, name, test, flip, m);
        }

        /// <summary>Number of mega boards (picture levels far bigger than the normal 48x48 limit).</summary>
        public const int MegaCount = 3;

        /// <summary>
        /// A huge picture board for pan-and-zoom play: 64, 80 or 96 cells wide, short arrows packed
        /// tightly into a big picture. Solvable by construction, like every generated board.
        /// </summary>
        public static SnakeLevel GenerateMega(int index)
        {
            index = Math.Max(0, Math.Min(MegaCount - 1, index));
            int n = 64 + 16 * index;
            var cfg = new SnakeConfig
            {
                N = n, Tier = 2, MinLen = 3, MaxLen = 8 + index, Hearts = 3,
                Hints = 6, Pulls = 4, Erasers = 3, RayW = 0.28, Turn = 0.5, Tag = LevelTag.None
            };
            int shapeSeed = 211 + index * 97;
            var R = new SnakeRandom(Seed(shapeSeed * 2654435761L, 9173 + index));
            var (name, test, flip, m) = MakeShape(shapeSeed, n, 0.5);
            return Build(845, cfg, R, name, test, flip, m);
        }

        /// <summary>
        /// A small fully-filled square board (Time Attack). <paramref name="seed"/> picks the layout.
        /// </summary>
        public static SnakeLevel GenerateSquare(int seed, int n)
        {
            n = Math.Max(4, Math.Min(MaxSquare, n));
            var cfg = new SnakeConfig
            {
                N = n, Tier = 0, MinLen = 2, MaxLen = Math.Max(3, n / 2 + 1), Hearts = 99,
                Hints = 0, Pulls = 0, Erasers = 0, RayW = .25, Turn = .45, Tag = LevelTag.None
            };
            var m = new bool[n, n];
            for (int r = 0; r < n; r++) for (int c = 0; c < n; c++) m[r, c] = true;
            ShapeTest square = (x, y) => Math.Abs(x) <= 1 && Math.Abs(y) <= 1;
            var R = new SnakeRandom(Seed(seed * 2246822519L, 77));
            return Build(0, cfg, R, "Square", square, 1, m);
        }

        public const int MaxSquare = 12;

        private static SnakeLevel Build(int level, SnakeConfig cfg, SnakeRandom R, string name, ShapeTest test, int flip, bool[,] m)
        {
            int n = cfg.N, minLen = cfg.MinLen, maxLen = cfg.MaxLen;
            var g = new int[n, n];
            var rayMax = new double[n * n];
            for (int i = 0; i < rayMax.Length; i++) rayMax[i] = double.NegativeInfinity;
            var pieces = new List<SnakePiece>();
            var cells = new List<(int r, int c)>();
            for (int r = 0; r < n; r++) for (int c = 0; c < n; c++) if (m[r, c]) cells.Add((r, c));
            bool Open(int r, int c) => Inb(n, r, c) && m[r, c] && g[r, c] == 0;

            void Add(int k, List<(int r, int c)> body, double o)
            {
                int id = pieces.Count + 1, dr = Dirs[k][0], dc = Dirs[k][1];
                var h = body[0];
                foreach (var b in body) g[b.r, b.c] = id;
                for (int rr = h.r + dr, cc = h.c + dc; Inb(n, rr, cc); rr += dr, cc += dc)
                    if (rayMax[rr * n + cc] < o) rayMax[rr * n + cc] = o;
                var cellsTailToHead = new List<(int r, int c)>(body); cellsTailToHead.Reverse();
                pieces.Add(new SnakePiece { Id = id, Dir = (SnakeDir)k, Cells = cellsTailToHead, Order = o });
            }

            var keys = new List<int> { 0, 1, 2, 3 };
            // Pass 1: build in order; a new head needs a clear path past everything already placed.
            for (int pass = 0; pass < 2; pass++)
            {
                R.Shuffle(cells);
                foreach (var (r, c) in cells)
                {
                    if (g[r, c] != 0) continue;
                    int bestK = -1; List<(int r, int c)> bestBody = null; double bestScore = double.NegativeInfinity;
                    var ks = new List<int>(keys); R.Shuffle(ks);
                    foreach (int k in ks)
                    {
                        int dr = Dirs[k][0], dc = Dirs[k][1];
                        var ray = new HashSet<int>(); int rr = r + dr, cc = c + dc; bool clear = true;
                        while (Inb(n, rr, cc)) { if (g[rr, cc] != 0) { clear = false; break; } ray.Add(rr * n + cc); rr += dr; cc += dc; }
                        if (!clear) continue;
                        int want = minLen + (int)Math.Floor(R.Next() * (maxLen - minLen + 1));
                        var body = new List<(int r, int c)> { (r, c) };
                        var used = new HashSet<int> { r * n + c };
                        int pr = r - dr, pc = c - dc; int[] dir = { -dr, -dc };
                        if (Open(pr, pc) && !ray.Contains(pr * n + pc))
                        {
                            body.Add((pr, pc)); used.Add(pr * n + pc);
                            while (body.Count < want)
                            {
                                var opts = new List<int[]> { dir, new[] { dir[1], dir[0] }, new[] { -dir[1], -dir[0] } };
                                R.Shuffle(opts);
                                if (R.Next() > cfg.Turn) { int di = opts.IndexOf(dir); if (di > 0) { opts.RemoveAt(di); opts.Insert(0, dir); } }
                                bool moved = false;
                                foreach (int[] d in opts)
                                {
                                    int nr = pr + d[0], nc = pc + d[1], key = nr * n + nc;
                                    if (Open(nr, nc) && !used.Contains(key) && !ray.Contains(key)) { pr = nr; pc = nc; dir = d; body.Add((nr, nc)); used.Add(key); moved = true; break; }
                                }
                                if (!moved) break;
                            }
                        }
                        double score = body.Count + ray.Count * cfg.RayW + R.Next();
                        if (bestBody == null || score > bestScore) { bestK = k; bestBody = body; bestScore = score; }
                    }
                    if (bestBody == null || bestBody.Count < (pass > 0 ? 2 : minLen)) continue;
                    Add(bestK, bestBody, pieces.Count);
                }
            }

            // Pass 2: fill every remaining dot (grow a tail, or add a new arrow at a safe build order).
            int[][] steps = { new[] { 1, 0 }, new[] { -1, 0 }, new[] { 0, 1 }, new[] { 0, -1 } };
            bool changed = true;
            for (int round = 0; changed && round < 12; round++)
            {
                changed = false;
                var shuffled = new List<(int r, int c)>(cells); R.Shuffle(shuffled);
                foreach (var (r, c) in shuffled)
                {
                    if (g[r, c] != 0) continue;
                    int x = r * n + c; bool done = false;
                    var st = new List<int[]>(steps); R.Shuffle(st);
                    foreach (int[] d in st)
                    {
                        int nr = r + d[0], nc = c + d[1];
                        if (!Inb(n, nr, nc) || g[nr, nc] == 0) continue;
                        SnakePiece p = pieces[g[nr, nc] - 1];
                        var t = p.Cells[0];
                        if (t.r != nr || t.c != nc || !(rayMax[x] < p.Order)) continue;
                        if (p.Cells.Count == 1) { int kr = Dirs[(int)p.Dir][0], kc = Dirs[(int)p.Dir][1]; if (r != nr - kr || c != nc - kc) continue; }
                        p.Cells.Insert(0, (r, c)); g[r, c] = p.Id; done = true; break;
                    }
                    if (!done)
                    {
                        double lo = rayMax[x];
                        var ks = new List<int>(keys); R.Shuffle(ks);
                        foreach (int k in ks)
                        {
                            int dr = Dirs[k][0], dc = Dirs[k][1]; double hi = double.PositiveInfinity;
                            for (int rr = r + dr, cc = c + dc; Inb(n, rr, cc); rr += dr, cc += dc) { int q = g[rr, cc]; if (q != 0 && pieces[q - 1].Order < hi) hi = pieces[q - 1].Order; }
                            if (hi > lo)
                            {
                                double o = double.IsNegativeInfinity(lo) ? (double.IsPositiveInfinity(hi) ? -1e9 + pieces.Count : hi - 1) : (double.IsPositiveInfinity(hi) ? lo + 1 : (lo + hi) / 2);
                                Add(k, new List<(int r, int c)> { (r, c) }, o); done = true; break;
                            }
                        }
                    }
                    if (done) changed = true;
                }
            }

            // Pass 3: join arrows end to end so short ones become long tangled ones.
            int cap = maxLen + 12;
            for (int round = 0; round < 6; round++)
            {
                for (int i = 0; i < rayMax.Length; i++) rayMax[i] = double.NegativeInfinity;
                foreach (SnakePiece p in pieces)
                {
                    if (p.Dead) continue;
                    int dr = Dirs[(int)p.Dir][0], dc = Dirs[(int)p.Dir][1]; var h = p.Head;
                    for (int rr = h.r + dr, cc = h.c + dc; Inb(n, rr, cc); rr += dr, cc += dc) if (rayMax[rr * n + cc] < p.Order) rayMax[rr * n + cc] = p.Order;
                }
                int joined = 0;
                var order = new List<SnakePiece>(pieces); R.Shuffle(order);
                foreach (SnakePiece q in order)
                {
                    if (q.Dead) continue;
                    var qh = q.Head;
                    var st = new List<int[]>(steps); R.Shuffle(st);
                    foreach (int[] d in st)
                    {
                        int nr = qh.r + d[0], nc = qh.c + d[1];
                        if (!Inb(n, nr, nc) || g[nr, nc] == 0 || g[nr, nc] == q.Id) continue;
                        SnakePiece p = pieces[g[nr, nc] - 1];
                        var t = p.Cells[0];
                        if (t.r != nr || t.c != nc || p.Cells.Count + q.Cells.Count > cap) continue;
                        if (p.Cells.Count == 1) { int kr = Dirs[(int)p.Dir][0], kc = Dirs[(int)p.Dir][1]; if (qh.r != nr - kr || qh.c != nc - kc) continue; }
                        bool ok = true;
                        foreach (var cell in q.Cells) if (!(rayMax[cell.r * n + cell.c] < p.Order)) { ok = false; break; }
                        if (!ok) continue;
                        var merged = new List<(int r, int c)>(q.Cells); merged.AddRange(p.Cells); p.Cells = merged;
                        foreach (var cell in q.Cells) g[cell.r, cell.c] = p.Id;
                        q.Dead = true; joined++; break;
                    }
                }
                if (joined == 0) break;
            }

            var outList = new List<SnakePiece>();
            foreach (SnakePiece p in pieces)
                if (!p.Dead) outList.Add(new SnakePiece { Id = outList.Count + 1, Dir = p.Dir, Cells = p.Cells, Order = p.Order });
            return new SnakeLevel { Level = level, N = n, Mask = m, Pieces = outList, PictureName = name, Picture = test, Flip = flip, Config = cfg };
        }
    }
}
