using System;
using System.Collections.Generic;
using System.Linq;

namespace ArrowQuest.Snake
{
    /// <summary>Inside-test of a picture on x,y in [-1,1] with y pointing down.</summary>
    public delegate bool ShapeTest(double x, double y);

    /// <summary>
    /// Picture shapes for the boards (ported from Slinqo): named pictures plus generated
    /// families (gears, roses, stars, polygons...) so boards keep changing for 999 levels.
    /// </summary>
    public static class ShapeLibrary
    {
        // ---- combinators ----
        private static ShapeTest C(double a, double b, double r) => (x, y) => (x - a) * (x - a) + (y - b) * (y - b) <= r * r;
        private static ShapeTest E(double a, double b, double rx, double ry) => (x, y) => Sq((x - a) / rx) + Sq((y - b) / ry) <= 1;
        private static ShapeTest Rc(double x0, double y0, double x1, double y1) => (x, y) => x >= x0 && x <= x1 && y >= y0 && y <= y1;
        private static ShapeTest B(double x0, double y0, double x1, double y1, double w) => (x, y) =>
        {
            double dx = x1 - x0, dy = y1 - y0;
            double t = Math.Max(0, Math.Min(1, ((x - x0) * dx + (y - y0) * dy) / (dx * dx + dy * dy)));
            return Sq(x - x0 - t * dx) + Sq(y - y0 - t * dy) <= w * w;
        };
        private static ShapeTest P(params double[] flat)
        {
            int n = flat.Length / 2;
            return (x, y) =>
            {
                bool c = false;
                for (int i = 0, j = n - 1; i < n; j = i++)
                {
                    double xi = flat[i * 2], yi = flat[i * 2 + 1], xj = flat[j * 2], yj = flat[j * 2 + 1];
                    if ((yi > y) != (yj > y) && x < (xj - xi) * (y - yi) / (yj - yi) + xi) c = !c;
                }
                return c;
            };
        }
        private static ShapeTest Pts(IList<double[]> pts) => P(pts.SelectMany(p => p).ToArray());
        private static ShapeTest U(params ShapeTest[] f) => (x, y) => { foreach (ShapeTest g in f) if (g(x, y)) return true; return false; };
        private static ShapeTest D(ShapeTest a, params ShapeTest[] b) => (x, y) => { if (!a(x, y)) return false; foreach (ShapeTest g in b) if (g(x, y)) return false; return true; };
        private static ShapeTest I(ShapeTest a, ShapeTest b) => (x, y) => a(x, y) && b(x, y);
        private static ShapeTest Mirror(ShapeTest f) => (x, y) => f(x, y) || f(-x, y);
        private static ShapeTest Ring(double a, double b, double r, double w) => D(C(a, b, r), C(a, b, r - w));
        private static ShapeTest ER(double a, double b, double rx, double ry, double ang)
        {
            double c = Math.Cos(ang), s = Math.Sin(ang);
            return (x, y) => { double X = (x - a) * c + (y - b) * s, Y = -(x - a) * s + (y - b) * c; return Sq(X / rx) + Sq(Y / ry) <= 1; };
        }
        private static ShapeTest Spiral(double a, double b, double r0, int turns, double w) => (x, y) =>
        {
            double r = Hypot(x - a, y - b), k = r0 / (turns * 2 * Math.PI);
            double t = Math.Atan2(y - b, x - a); if (t < 0) t += 2 * Math.PI;
            for (int m = 0; m <= turns; m++) { double th = t + 2 * Math.PI * m; if (th > turns * 2 * Math.PI) break; if (Math.Abs(r - k * th) <= w) return true; }
            return false;
        };
        private static ShapeTest Arc(double a, double b, double r, double w, double t0, double t1) => (x, y) =>
        {
            double d = Hypot(x - a, y - b); if (d > r || d < r - w) return false;
            double t = Math.Atan2(y - b, x - a); while (t < t0) t += 2 * Math.PI; return t <= t1;
        };
        private static List<double[]> StarPts(int k, double inner)
        {
            var l = new List<double[]>();
            for (int i = 0; i < k * 2; i++) { double a = -Math.PI / 2 + i * Math.PI / k, r = i % 2 == 1 ? inner : 1; l.Add(new[] { r * Math.Cos(a), r * Math.Sin(a) * 1.02 + .06 }); }
            return l;
        }
        private static double Sq(double v) => v * v;
        private static double Hypot(double a, double b) => Math.Sqrt(a * a + b * b);

        public struct Named
        {
            public string Name;
            public ShapeTest Test;
            public Named(string n, ShapeTest t) { Name = n; Test = t; }
        }

        /// <summary>Sample open look: boards of named objects follow the silhouette of their rendered picture.</summary>
        public static bool UseObjectMasks;
        private static readonly Dictionary<string, ShapeTest> _objTests = new Dictionary<string, ShapeTest>();

        /// <summary>Generated shapes with a number in their name (Gear (7 teeth), Ring of 9) share one object picture.</summary>
        public static string ObjectKey(string name)
        {
            if (name == null) return null;
            if (name.StartsWith("Gear")) return "Gear";
            if (name.StartsWith("Ring of")) return "Ring";
            return name;
        }

        public static bool TryObject(string name, out ShapeTest test)
        {
            name = ObjectKey(name);
            test = null;
            if (!UseObjectMasks || name == null || !ObjectMasks.Data.TryGetValue(name, out string[] rows)) return false;
            if (_objTests.TryGetValue(name, out test)) return true;
            int n = rows.Length;
            var g = new bool[n, n];
            for (int r = 0; r < n; r++) for (int c = 0; c < n; c++) g[r, c] = rows[r][c] == '1';
            // keep the biggest blob only and drop 1-cell strings (stems, balloon string)
            var lab = new int[n, n]; int best = 0, bestId = 0, id = 0;
            for (int r = 0; r < n; r++) for (int c = 0; c < n; c++)
            {
                if (!g[r, c] || lab[r, c] != 0) continue;
                id++; int cnt = 0; var st = new Stack<int>(); st.Push(r * n + c); lab[r, c] = id;
                while (st.Count > 0)
                {
                    int p = st.Pop(); int pr = p / n, pc = p % n; cnt++;
                    int[] dr = { 1, -1, 0, 0 }, dc = { 0, 0, 1, -1 };
                    for (int k = 0; k < 4; k++) { int qr = pr + dr[k], qc = pc + dc[k]; if (qr >= 0 && qc >= 0 && qr < n && qc < n && g[qr, qc] && lab[qr, qc] == 0) { lab[qr, qc] = id; st.Push(qr * n + qc); } }
                }
                if (cnt > best) { best = cnt; bestId = id; }
            }
            var keep = new bool[n, n];
            for (int r = 0; r < n; r++) for (int c = 0; c < n; c++)
            {
                if (lab[r, c] != bestId) continue;
                int nb = 0;
                if (r > 0 && lab[r - 1, c] == bestId) nb++; if (r < n - 1 && lab[r + 1, c] == bestId) nb++;
                if (c > 0 && lab[r, c - 1] == bestId) nb++; if (c < n - 1 && lab[r, c + 1] == bestId) nb++;
                keep[r, c] = nb >= 2;
            }
            test = (x, y) =>
            {
                int c = (int)((x + 1) * .5 * n), r = (int)((y + 1) * .5 * n);
                return c >= 0 && r >= 0 && c < n && r < n && keep[r, c];
            };
            _objTests[name] = test;
            return true;
        }
        public static readonly Named[] Shapes = Build();

        private static Named[] Build()
        {
            var s = new List<Named>
            {
                new Named("Heart", (x, y) => { double X = x * 1.25, Y = -(y * 1.3) + .3; return Math.Pow(X * X + Y * Y - 1, 3) - X * X * Y * Y * Y <= 0; }),
                new Named("Lighthouse", U(P(-.2, -.42, .2, -.42, .3, .76, -.3, .76), Rc(-.17, -.66, .17, -.42), P(-.26, -.66, .26, -.66, 0, -.94), Rc(-.32, -.46, .32, -.4), Rc(-.62, .76, .62, .94), Mirror(P(.22, -.6, .95, -.82, .95, -.38)))),
                new Named("Star", Pts(StarPts(5, .48))),
                new Named("Sailboat", U(P(-.88, .38, .88, .38, .62, .66, -.62, .66), B(0, -.95, 0, .38, .045), P(.06, -.9, .06, .28, .74, .28), P(-.06, -.72, -.06, .28, -.62, .28), B(-.95, .86, .95, .86, .05))),
                new Named("Ring", (x, y) => { double r = x * x + y * y; return r <= 1 && r >= .25; }),
                new Named("Cactus", U(B(0, -.78, 0, .8, .2), B(-.52, -.25, -.52, .22, .12), B(-.52, .22, 0, .22, .12), B(.52, -.48, .52, .02, .12), B(.52, .02, 0, .02, .12), P(-.42, .68, .42, .68, .32, .98, -.32, .98))),
                new Named("Flower", (x, y) => { double r = Hypot(x, y), t = Math.Atan2(y, x); return r <= .62 + .38 * Math.Abs(Math.Cos(3 * t)) || r < .35; }),
                new Named("Anchor", U(B(0, -.58, 0, .72, .08), D(C(0, -.76, .2), C(0, -.76, .09)), B(-.42, -.44, .42, -.44, .07), I(D(C(0, .18, .7), C(0, .18, .55)), (x, y) => y > .22), Mirror(P(.78, .38, .56, .12, .52, .5)))),
                new Named("Key", U(D(C(-.5, 0, .42), C(-.5, 0, .18)), Rc(-.12, -.08, .92, .08), Rc(.56, .08, .66, .34), Rc(.76, .08, .86, .24))),
                new Named("Moon", (x, y) => x * x + y * y <= 1 && Sq(x - .45) + Sq(y + .15) > .55),
                new Named("Guitar", U(D(U(C(0, .48, .44), C(0, .02, .33)), C(0, .22, .12)), Rc(-.06, -.86, .06, 0), Rc(-.13, -1, .13, -.8))),
                new Named("Umbrella", U(D(I(C(0, .08, .92), (x, y) => y <= .08), C(-.61, .12, .16), C(0, .12, .16), C(.61, .12, .16)), B(0, -.92, 0, -.82, .04), B(0, .08, 0, .72, .05), I(D(C(-.16, .72, .18), C(-.16, .72, .08)), (x, y) => y > .72))),
                new Named("Cat", U(C(0, -.48, .3), P(-.3, -.6, -.25, -.95, -.06, -.72), P(.3, -.6, .25, -.95, .06, -.72), E(0, .32, .45, .56), B(.4, .78, .86, .22, .075), B(.86, .22, .8, -.05, .075))),
                new Named("Butterfly", U(C(-.45, -.35, .4), C(.45, -.35, .4), C(-.36, .38, .3), C(.36, .38, .3), B(0, -.58, 0, .74, .07), B(0, -.58, -.3, -.95, .03), B(0, -.58, .3, -.95, .03))),
                new Named("Rocket", U(D(E(0, -.12, .28, .8), C(0, -.25, .1)), Mirror(P(.22, .28, .55, .72, .24, .62)), P(-.14, .66, .14, .66, 0, .98))),
                new Named("Fish", U(D(E(-.12, 0, .66, .42), C(-.5, -.08, .07)), P(.42, 0, .95, -.42, .95, .42), P(-.25, -.38, .05, -.68, .15, -.36))),
                new Named("Mushroom", U(D(I(E(0, -.08, .92, .72), (x, y) => y <= .06), C(-.4, -.3, .12), C(.3, -.42, .1), C(.02, -.6, .08)), Rc(-.22, .06, .22, .82), Rc(-.42, .82, .42, .92))),
                new Named("Diamond", (x, y) => Math.Abs(x) + Math.Abs(y) <= 1.05),
                new Named("Tree", U(P(0, -.98, .42, -.42, -.42, -.42), P(0, -.62, .62, .08, -.62, .08), P(0, -.22, .82, .58, -.82, .58), Rc(-.12, .58, .12, .95))),
                new Named("Clover", U(C(0, -.42, .34), C(.42, 0, .34), C(0, .42, .34), C(-.42, 0, .34), B(.1, .3, .55, .95, .05))),
                new Named("Apple", U(C(-.22, .12, .62), C(.22, .12, .62), B(0, -.5, .08, -.85, .06), ER(.3, -.72, .22, .1, -.5))),
                new Named("Pear", U(C(0, .38, .55), C(0, -.25, .34), B(0, -.55, .06, -.9, .05))),
                new Named("Cherries", U(C(-.42, .52, .3), C(.38, .6, .3), B(-.42, .25, .05, -.75, .04), B(.38, .32, .05, -.75, .04), ER(.25, -.78, .25, .1, .3))),
                new Named("Leaf", U(ER(0, -.05, .45, .85, .5), B(.25, .55, .5, .95, .05))),
                new Named("Bell", U(P(-.25, -.6, .25, -.6, .45, .1, .75, .55, -.75, .55), C(0, -.6, .25), C(0, .68, .15), Ring(0, -.88, .1, .04))),
                new Named("Crown", U(P(-.85, .55, .85, .55, .9, -.45, .45, 0, 0, -.7, -.45, 0, -.9, -.45), Rc(-.85, .55, .85, .78), C(-.9, -.5, .1), C(0, -.75, .1), C(.9, -.5, .1))),
                new Named("Cup", U(D(P(-.6, -.6, .6, -.6, .45, .6, -.45, .6), Rc(-.4, -.8, .4, -.45)), Ring(.62, -.05, .33, .12), Rc(-.7, .6, .7, .75))),
                new Named("Light bulb", U(C(0, -.3, .6), P(-.3, .15, .3, .15, .25, .55, -.25, .55), Rc(-.27, .55, .27, .82), C(0, .85, .12))),
                new Named("Tent", U(P(0, -.9, .95, .75, -.95, .75), B(0, -.9, 0, -1, .03), P(0, -1, .3, -.92, 0, -.84))),
                new Named("Mountains", U(P(-1, .8, -.35, -.6, .3, .8), P(-.2, .8, .4, -.9, 1, .8))),
                new Named("Sun", U(new[] { C(0, 0, .48) }.Concat(Enumerable.Range(0, 12).Select(i => { double a = i * Math.PI / 6; return B(.55 * Math.Cos(a), .55 * Math.Sin(a), .95 * Math.Cos(a), .95 * Math.Sin(a), .07); })).ToArray())),
                new Named("Cloud", U(C(-.45, .15, .38), C(.05, -.15, .48), C(.5, .12, .38), Rc(-.45, .1, .5, .52), C(-.82, .3, .22), C(.85, .32, .22))),
                new Named("Raindrop", U(C(0, .3, .55), P(0, -.95, .48, .05, -.48, .05))),
                new Named("Lightning", P(.15, -1, -.55, .15, -.05, .15, -.25, 1, .55, -.2, .05, -.2, .35, -1)),
                new Named("Planet", U(C(0, 0, .48), D(ER(0, 0, .98, .28, -.35), ER(0, 0, .72, .14, -.35)))),
                new Named("UFO", U(E(0, .1, .95, .25), I(C(0, .05, .45), (x, y) => y <= .05), B(-.5, .35, -.7, .7, .04), B(.5, .35, .7, .7, .04), B(0, .35, 0, .75, .04))),
                new Named("Car", U(Rc(-.95, 0, .95, .42), P(-.55, 0, -.3, -.42, .35, -.42, .6, 0), C(-.55, .45, .24), C(.55, .45, .24))),
                new Named("Airplane", U(E(0, 0, .95, .14), P(-.15, -.05, .25, -.05, -.05, -.85, -.3, -.85), P(-.15, .05, .25, .05, -.05, .85, -.3, .85), P(-.95, 0, -.7, 0, -.85, -.4, -.98, -.4))),
                new Named("Whale", U(E(-.1, .1, .75, .42), P(.55, 0, .95, -.45, .98, -.15, .75, .1), P(.55, 0, .95, .25, .8, .35), B(-.4, -.32, -.45, -.6, .04), B(-.45, -.6, -.3, -.75, .04), B(-.45, -.6, -.6, -.75, .04))),
                new Named("Owl", D(U(E(0, .15, .6, .78), P(-.55, -.45, -.45, -.9, -.15, -.55), P(.55, -.45, .45, -.9, .15, -.55), E(0, .95, .4, .06)), C(-.25, -.2, .15), C(.25, -.2, .15))),
                new Named("Turtle", U(I(E(0, .15, .75, .6), (x, y) => y <= .25), C(.85, .05, .2), E(-.5, .35, .15, .22), E(.45, .35, .15, .22), P(-.75, .15, -.98, .25, -.75, .3))),
                new Named("Snail", U(I(Spiral(.15, -.05, .62, 3, .09), C(.15, -.05, .66)), C(.15, -.05, .12), Rc(-.95, .45, .85, .62), B(-.75, .45, -.85, .1, .06), B(-.85, .1, -.95, -.15, .03), B(-.85, .1, -.7, -.15, .03))),
                new Named("Duck", U(E(.05, .3, .75, .42), C(-.45, -.35, .32), P(-.75, -.4, -1, -.3, -.75, -.22), P(.6, .1, .98, -.15, .8, .35))),
                new Named("Rabbit", U(C(0, .25, .55), ER(-.22, -.6, .13, .42, -.15), ER(.22, -.6, .13, .42, .15), C(.55, .55, .15))),
                new Named("Bear", U(C(0, .1, .68), C(-.58, -.5, .25), C(.58, -.5, .25))),
                new Named("Bone", U(Rc(-.6, -.15, .6, .15), C(-.65, -.22, .2), C(-.65, .22, .2), C(.65, -.22, .2), C(.65, .22, .2))),
                new Named("Paw print", U(E(0, .35, .45, .38), C(-.55, -.2, .18), C(-.2, -.55, .18), C(.2, -.55, .18), C(.55, -.2, .18))),
                new Named("Hammer", U(Rc(-.08, -.45, .08, .95), P(-.7, -.85, .5, -.85, .7, -.65, .7, -.45, -.7, -.45))),
                new Named("Pencil", U(Rc(-.15, -.9, .15, .5), P(-.15, .5, .15, .5, 0, .95), Rc(-.15, -.98, .15, -.85))),
                new Named("Trophy", U(D(I(E(0, -.5, .55, .75), (x, y) => y >= -.85), Rc(-1, -2, 1, -.85)), Ring(-.55, -.45, .25, .08), Ring(.55, -.45, .25, .08), Rc(-.08, .2, .08, .6), Rc(-.4, .6, .4, .8))),
                new Named("Gem", P(-.9, -.3, -.5, -.75, .5, -.75, .9, -.3, 0, .9)),
                new Named("Ice cream", U(C(0, -.4, .45), C(-.35, -.15, .25), C(.35, -.15, .25), P(-.45, -.05, .45, -.05, 0, .98))),
                new Named("Cupcake", U(C(0, -.35, .45), C(-.4, -.15, .28), C(.4, -.15, .28), P(-.6, 0, .6, 0, .45, .8, -.45, .8), C(0, -.85, .1))),
                new Named("Lollipop", U(C(0, -.35, .55), Rc(-.05, .15, .05, .98))),
                new Named("Pizza slice", D(P(-.75, -.75, .75, -.75, 0, .95), C(-.2, -.35, .1), C(.2, -.15, .08), C(0, .25, .08))),
                new Named("Donut", D(C(0, 0, .9), C(0, 0, .32))),
                new Named("Clock", U(Ring(0, 0, .9, .14), B(0, 0, 0, -.55, .06), B(0, 0, .42, .2, .06), C(0, 0, .1))),
                new Named("Envelope", D(Rc(-.9, -.55, .9, .55), B(-.85, -.5, 0, .1, .04), B(.85, -.5, 0, .1, .04))),
                new Named("Music note", U(ER(-.35, .6, .32, .22, -.4), Rc(-.1, -.85, .02, .58), P(-.04, -.85, .6, -.55, .6, -.3, -.04, -.55))),
                new Named("Chess pawn", U(C(0, -.6, .26), P(-.15, -.4, .15, -.4, .35, .45, -.35, .45), Rc(-.55, .45, .55, .65), Rc(-.65, .65, .65, .85))),
                new Named("Robot", U(Rc(-.45, -.85, .45, -.3), Rc(-.6, -.2, .6, .55), Rc(-.95, -.15, -.68, .35), Rc(.68, -.15, .95, .35), Rc(-.45, .55, -.18, .95), Rc(.18, .55, .45, .95), B(0, -.85, 0, -1, .03))),
                new Named("Ghost", D(U(C(0, -.25, .6), Rc(-.6, -.25, .6, .7), C(-.45, .72, .15), C(-.15, .72, .15), C(.15, .72, .15), C(.45, .72, .15)), C(-.22, -.35, .12), C(.22, -.35, .12))),
                new Named("Sword", U(P(-.08, -1, .08, -1, .08, .35, -.08, .35), P(-.08, -1, .08, -1, 0, -1.1), Rc(-.4, .35, .4, .45), Rc(-.06, .45, .06, .85), C(0, .9, .1))),
                new Named("Puzzle piece", U(D(Rc(-.6, -.6, .6, .6), C(-.6, 0, .18)), C(0, -.6, .2), C(.6, 0, .2))),
                new Named("Kite", U(P(0, -.95, .55, -.15, 0, .45, -.55, -.15), B(0, .45, .2, .95, .03))),
                new Named("Balloon", U(E(0, -.2, .55, .68), P(0, .42, .1, .55, -.1, .55), B(0, .55, .15, .98, .03))),
                new Named("Gift", U(Rc(-.75, -.25, .75, .85), Rc(-.85, -.45, .85, -.2), ER(-.28, -.62, .28, .15, .4), ER(.28, -.62, .28, .15, -.4))),
                new Named("Snowman", U(C(0, .48, .45), C(0, -.15, .33), C(0, -.62, .24), Rc(-.25, -.98, .25, -.8), Rc(-.35, -.82, .35, -.78))),
                new Named("Pumpkin", U(E(-.35, .15, .42, .65), E(.35, .15, .42, .65), E(0, .15, .4, .72), Rc(-.07, -.85, .07, -.5))),
                new Named("Candle", U(Rc(-.25, -.3, .25, .9), ER(0, -.6, .12, .24, 0), Rc(-.4, .85, .4, .95))),
                new Named("Bat", P(0, -.3, .2, -.5, .25, -.25, .6, -.45, 1, -.15, .75, .05, .55, .3, .3, .1, 0, .45, -.3, .1, -.55, .3, -.75, .05, -1, -.15, -.6, -.45, -.25, -.25, -.2, -.5)),
                new Named("Starfish", U(Pts(StarPts(5, .42)), C(0, .06, .36))),
                new Named("Ladybug", U(C(0, .15, .72), C(0, -.68, .28), B(-.12, -.9, -.35, -1, .03), B(.12, -.9, .35, -1, .03))),
                new Named("Tulip", U(P(-.45, -.75, -.22, -.5, 0, -.8, .22, -.5, .45, -.75, .45, -.25, 0, .05, -.45, -.25), Rc(-.04, 0, .04, .95), ER(.3, .55, .25, .1, -.6))),
                new Named("Acorn", U(I(E(0, .2, .5, .7), (x, y) => y >= -.2), E(0, -.3, .6, .25), B(0, -.5, .1, -.85, .06))),
                new Named("Banana", Arc(.25, -.65, 1.2, .3, Math.PI * .55, Math.PI * .98)),
                new Named("Carrot", U(P(-.32, -.45, .32, -.45, 0, .98), ER(-.15, -.7, .08, .3, -.3), ER(.15, -.7, .08, .3, .3), ER(0, -.75, .08, .3, 0))),
                new Named("House", U(P(0, -.9, .9, -.1, -.9, -.1), D(Rc(-.7, -.1, .7, .85), Rc(-.15, .35, .15, .85)), Rc(.4, -.8, .58, -.4))),
                new Named("Arrow sign", P(-.9, -.25, .2, -.25, .2, -.6, .95, 0, .2, .6, .2, .25, -.9, .25)),
            };
            return s.ToArray();
        }

        /// <summary>Generated picture families: each level gets its own numbers.</summary>
        public static Named Family(SnakeRandom r)
        {
            int f = (int)(r.Next() * 10);
            switch (f)
            {
                case 0:
                {
                    int k = 6 + (int)(r.Next() * 10);
                    return new Named($"Gear ({k} teeth)", (x, y) => { double rr = Hypot(x, y), t = Math.Atan2(y, x); return rr <= .68 + (Math.Cos(k * t) > 0 ? .24 : 0) && rr >= .22; });
                }
                case 1:
                {
                    int k = 3 + (int)(r.Next() * 6);
                    return new Named($"Rose ({2 * k} petals)", (x, y) => { double rr = Hypot(x, y), t = Math.Atan2(y, x); return rr <= .97 * Math.Pow(Math.Abs(Math.Cos(k * t)), .8) || rr < .2; });
                }
                case 2:
                {
                    int k = 5 + (int)(r.Next() * 8); double q = .35 + r.Next() * .3;
                    return new Named($"{k}-point star", Pts(StarPts(k, q)));
                }
                case 3:
                {
                    int k = 3 + (int)(r.Next() * 7); double o = r.Next() * Math.PI;
                    string[] names = { "Triangle", "Square", "Pentagon", "Hexagon", "Heptagon", "Octagon", "Nonagon" };
                    return new Named(names[k - 3], Pts(Enumerable.Range(0, k).Select(i => new[] { Math.Cos(o + i * 2 * Math.PI / k), Math.Sin(o + i * 2 * Math.PI / k) }).ToList()));
                }
                case 4:
                {
                    double e = .6 + r.Next() * 3.4;
                    return new Named(e < 1 ? "Astroid" : "Squircle", (x, y) => Math.Pow(Math.Abs(x), e) + Math.Pow(Math.Abs(y), e) <= .95);
                }
                case 5:
                {
                    int t = 2 + (int)(r.Next() * 2);
                    return new Named("Spiral", U(Spiral(0, 0, .95, t, .13), C(0, 0, .18)));
                }
                case 6:
                {
                    int k = 3 + (int)(r.Next() * 3); double rad = .75 / k + .03;
                    var cs = new List<ShapeTest>();
                    for (int i = 0; i < k; i++) for (int j = 0; j < k; j++) cs.Add(C(-1 + (2.0 * i + 1) / k, -1 + (2.0 * j + 1) / k, rad));
                    return new Named($"Dots {k}x{k}", U(cs.ToArray()));
                }
                case 7:
                {
                    int k = 6 + (int)(r.Next() * 7);
                    return new Named($"Ring of {k}", U(Enumerable.Range(0, k).Select(i => C(.68 * Math.Cos(i * 2 * Math.PI / k), .68 * Math.Sin(i * 2 * Math.PI / k), .25 + 1.0 / k)).ToArray()));
                }
                case 8:
                {
                    Named a = Shapes[(int)(r.Next() * Shapes.Length)];
                    int k = r.Next() < .5 ? 2 : 3;
                    ShapeTest fa = a.Test;
                    return new Named($"{a.Name} x{k * k}", (x, y) =>
                    {
                        int i = (int)Math.Floor((x + 1) / 2 * k), j = (int)Math.Floor((y + 1) / 2 * k);
                        if (i < 0 || j < 0 || i >= k || j >= k) return false;
                        return fa(((x + 1) / 2 * k - i) * 2 - 1, ((y + 1) / 2 * k - j) * 2 - 1);
                    });
                }
                default:
                {
                    Named a = Shapes[(int)(r.Next() * Shapes.Length)], b = Shapes[(int)(r.Next() * Shapes.Length)];
                    ShapeTest f1 = a.Test, f2 = b.Test;
                    return new Named($"{a.Name} and {b.Name}", (x, y) => x < 0 ? f1(x * 2 + 1, y * 2 * .9) : f2(x * 2 - 1, y * 2 * .9));
                }
            }
        }

        /// <summary>Organic metaball blob (fallback when a picture is too thin for the board).</summary>
        public static Named Blob(SnakeRandom r)
        {
            int count = 6 + (int)(r.Next() * 5);
            var c = new double[count][];
            for (int i = 0; i < count; i++) c[i] = new[] { r.Next() * 1.2 - .6, r.Next() * 1.2 - .6, .18 + r.Next() * .18 };
            return new Named("Blob", (x, y) =>
            {
                double s = 0;
                foreach (double[] q in c) s += q[2] * q[2] / (Sq(x - q[0]) + Sq(y - q[1]) + .01);
                return s >= 1.1;
            });
        }
    }
}
