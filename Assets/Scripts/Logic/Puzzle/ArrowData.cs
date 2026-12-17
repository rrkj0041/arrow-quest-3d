using System;

namespace ArrowQuest.Puzzle
{
    /// <summary>One arrow tile as plain data: where it sits, where it points and its color slot.</summary>
    [Serializable]
    public struct ArrowData : IEquatable<ArrowData>
    {
        public int Id;
        public int X;
        public int Y;
        public ArrowDirection Direction;
        /// <summary>Index into the view's color palette (purely cosmetic).</summary>
        public int ColorIndex;

        public ArrowData(int id, int x, int y, ArrowDirection direction, int colorIndex = 0)
        {
            Id = id;
            X = x;
            Y = y;
            Direction = direction;
            ColorIndex = colorIndex;
        }

        public bool Equals(ArrowData o) => Id == o.Id && X == o.X && Y == o.Y && Direction == o.Direction && ColorIndex == o.ColorIndex;
        public override bool Equals(object obj) => obj is ArrowData o && Equals(o);
        public override int GetHashCode() => ((Id * 397 ^ X) * 397 ^ Y) * 397 ^ (int)Direction;
        public override string ToString() => $"#{Id}({X},{Y}){Direction.ToChar()}";
    }

    /// <summary>A static obstacle cell (an ice block in Snow Valley). Arrows cannot pass through it.</summary>
    [Serializable]
    public struct CellPos : IEquatable<CellPos>
    {
        public int X;
        public int Y;
        public CellPos(int x, int y) { X = x; Y = y; }
        public bool Equals(CellPos o) => X == o.X && Y == o.Y;
        public override bool Equals(object obj) => obj is CellPos o && Equals(o);
        public override int GetHashCode() => X * 7919 + Y;
        public override string ToString() => $"({X},{Y})";
    }
}
