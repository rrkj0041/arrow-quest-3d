using System.Collections.Generic;

namespace ArrowQuest.Snake
{
    /// <summary>Keeps the last few generated boards (generation is deterministic, up to ~65 ms on big boards).</summary>
    public static class SnakeLevelCache
    {
        private const int Capacity = 4;
        private static readonly LinkedList<SnakeLevel> _recent = new LinkedList<SnakeLevel>();

        public static SnakeLevel Get(int level)
        {
            for (LinkedListNode<SnakeLevel> n = _recent.First; n != null; n = n.Next)
            {
                if (n.Value.Level != level) continue;
                _recent.Remove(n);
                _recent.AddFirst(n);
                return n.Value;
            }
            SnakeLevel lv = SnakeGenerator.Generate(level);
            _recent.AddFirst(lv);
            while (_recent.Count > Capacity) _recent.RemoveLast();
            return lv;
        }
    }
}
