using System.Collections.Generic;

namespace ArrowQuest.Snake
{
    /// <summary>Keeps the last few generated boards (generation is deterministic, up to ~65 ms on big boards).</summary>
    public static class SnakeLevelCache
    {
        private const int Capacity = 4;
        private static readonly LinkedList<SnakeLevel> _recent = new LinkedList<SnakeLevel>();

        public static SnakeLevel Get(int level) => Get(level, LevelTags.Of(level));

        /// <summary>Board for a level number with an explicit tag (daily / weekly boards reuse level numbers).</summary>
        public static SnakeLevel Get(int level, LevelTag tag)
        {
            for (LinkedListNode<SnakeLevel> n = _recent.First; n != null; n = n.Next)
            {
                if (n.Value.Level != level || n.Value.Config.Tag != tag) continue;
                _recent.Remove(n);
                _recent.AddFirst(n);
                return n.Value;
            }
            SnakeLevel lv = SnakeGenerator.Generate(level, tag);
            _recent.AddFirst(lv);
            while (_recent.Count > Capacity) _recent.RemoveLast();
            return lv;
        }
    }
}
