using System;

namespace ArrowQuest.Puzzle
{
    /// <summary>The four directions an arrow tile can point. Grid y grows upward (Up = +y).</summary>
    public enum ArrowDirection
    {
        Up = 0,
        Right = 1,
        Down = 2,
        Left = 3
    }

    public static class ArrowDirectionUtil
    {
        public static readonly ArrowDirection[] All = { ArrowDirection.Up, ArrowDirection.Right, ArrowDirection.Down, ArrowDirection.Left };

        public static int Dx(this ArrowDirection d)
        {
            switch (d)
            {
                case ArrowDirection.Right: return 1;
                case ArrowDirection.Left: return -1;
                default: return 0;
            }
        }

        public static int Dy(this ArrowDirection d)
        {
            switch (d)
            {
                case ArrowDirection.Up: return 1;
                case ArrowDirection.Down: return -1;
                default: return 0;
            }
        }

        public static ArrowDirection Opposite(this ArrowDirection d) => (ArrowDirection)(((int)d + 2) % 4);

        /// <summary>Clockwise rotation in degrees from "Up" (used by views to orient the arrow mesh).</summary>
        public static float Degrees(this ArrowDirection d) => (int)d * 90f;

        /// <summary>Layout character: ^ &gt; v &lt;.</summary>
        public static char ToChar(this ArrowDirection d)
        {
            switch (d)
            {
                case ArrowDirection.Up: return '^';
                case ArrowDirection.Right: return '>';
                case ArrowDirection.Down: return 'v';
                default: return '<';
            }
        }

        public static bool TryFromChar(char c, out ArrowDirection d)
        {
            switch (c)
            {
                case '^': case 'U': case 'u': d = ArrowDirection.Up; return true;
                case '>': case 'R': case 'r': d = ArrowDirection.Right; return true;
                case 'v': case 'V': case 'D': case 'd': d = ArrowDirection.Down; return true;
                case '<': case 'L': case 'l': d = ArrowDirection.Left; return true;
                default: d = ArrowDirection.Up; return false;
            }
        }

        public static ArrowDirection Parse(string s)
        {
            if (string.IsNullOrEmpty(s)) throw new ArgumentException("empty direction");
            if (s.Length == 1 && TryFromChar(s[0], out ArrowDirection d)) return d;
            return (ArrowDirection)Enum.Parse(typeof(ArrowDirection), s, true);
        }
    }
}
