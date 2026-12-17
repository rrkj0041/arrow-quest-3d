using System;
using System.Collections.Generic;
using ArrowQuest.Puzzle;

namespace ArrowQuest.Progression
{
    /// <summary>
    /// Owns the level definitions and lazily generates (then caches) each level's board, so a
    /// level is generated at most once per run. Generation is deterministic, so the cache is
    /// purely a speed optimisation.
    /// </summary>
    public sealed class LevelRepository
    {
        private readonly List<LevelDefinition> _levels;
        private readonly Dictionary<int, BoardState> _boards = new Dictionary<int, BoardState>();
        private readonly PuzzleRules _rules;

        public LevelRepository(IList<LevelDefinition> levels, PuzzleRules rules)
        {
            _levels = new List<LevelDefinition>(levels ?? throw new ArgumentNullException(nameof(levels)));
            _rules = rules ?? PuzzleRules.Baseline();
        }

        public int Count => _levels.Count;
        public PuzzleRules Rules => _rules;

        public LevelDefinition Get(int number)
        {
            if (number < 1 || number > _levels.Count) throw new ArgumentOutOfRangeException(nameof(number));
            return _levels[number - 1];
        }

        public bool Exists(int number) => number >= 1 && number <= _levels.Count;

        /// <summary>A fresh copy of the level's starting board.</summary>
        public BoardState GetBoard(int number)
        {
            if (!_boards.TryGetValue(number, out BoardState b))
            {
                b = Get(number).CreateBoard(_rules);
                _boards[number] = b;
            }
            return b.Clone();
        }
    }
}
