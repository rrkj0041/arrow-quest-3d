using System;
using ArrowQuest.Data;

namespace ArrowQuest.Progression
{
    public struct CompletionResult
    {
        public int Level;
        public int Stars;
        public int PreviousStars;
        public bool FirstCompletion;
        public bool NewBest;
        public bool UnlockedNextLevel;
        public bool UnlockedNextWorld;
        /// <summary>The next level opens a new area (new environment every 10 levels).</summary>
        public bool UnlockedNewArea;
        public bool CompletedWorld;
    }

    /// <summary>
    /// Level and world unlocking, completion and best-star tracking. A level is playable when
    /// it is &lt;= HighestUnlockedLevel; completing the highest one unlocks the next.
    /// Completing the last level of a world unlocks the next world.
    /// </summary>
    public sealed class ProgressManager
    {
        private readonly PlayerData _data;
        private readonly int _totalLevels;

        public event Action Changed;

        public ProgressManager(PlayerData data, int totalLevels = LevelCatalog.TotalLevels)
        {
            _data = data ?? throw new ArgumentNullException(nameof(data));
            _totalLevels = totalLevels;
        }

        public int HighestUnlockedLevel => _data.HighestUnlockedLevel;
        public int HighestUnlockedWorld => _data.HighestUnlockedWorld;

        public bool IsLevelUnlocked(int level) => level >= 1 && level <= _totalLevels && level <= _data.HighestUnlockedLevel;
        public bool IsWorldUnlocked(int world) => world >= 0 && world < LevelCatalog.WorldCount && world <= _data.HighestUnlockedWorld;
        public int GetStars(int level) => _data.GetStars(level);
        public bool IsCompleted(int level) => _data.IsCompleted(level);

        /// <summary>The level "Continue" should open: the first unlocked level not yet completed.</summary>
        public int CurrentLevel
        {
            get
            {
                for (int n = 1; n <= Math.Min(_data.HighestUnlockedLevel, _totalLevels); n++)
                    if (!_data.IsCompleted(n)) return n;
                return Math.Min(_data.HighestUnlockedLevel, _totalLevels);
            }
        }

        public int CompletedInStage(int world, int stage)
        {
            int c = 0;
            for (int n = LevelCatalog.FirstLevelOfStage(world, stage); n <= LevelCatalog.LastLevelOfStage(world, stage); n++)
                if (_data.IsCompleted(n)) c++;
            return c;
        }

        public bool IsStageUnlocked(int world, int stage) => IsLevelUnlocked(LevelCatalog.FirstLevelOfStage(world, stage));

        public int CompletedInWorld(int world)
        {
            int c = 0;
            for (int n = LevelCatalog.FirstLevelOfWorld(world); n <= LevelCatalog.LastLevelOfWorld(world); n++)
                if (_data.IsCompleted(n)) c++;
            return c;
        }

        public int StarsInWorld(int world)
        {
            int s = 0;
            for (int n = LevelCatalog.FirstLevelOfWorld(world); n <= LevelCatalog.LastLevelOfWorld(world); n++)
                s += _data.GetStars(n);
            return s;
        }

        public float WorldCompletion(int world) => CompletedInWorld(world) / (float)LevelCatalog.LevelsInWorld(world);
        public bool IsWorldComplete(int world) => CompletedInWorld(world) == LevelCatalog.LevelsInWorld(world);

        public CompletionResult RecordCompletion(int level, int stars)
        {
            if (level < 1 || level > _totalLevels) throw new ArgumentOutOfRangeException(nameof(level));
            if (!IsLevelUnlocked(level)) throw new InvalidOperationException($"Level {level} is locked");
            stars = Math.Max(1, Math.Min(3, stars));
            int world = LevelCatalog.WorldOf(level);
            bool worldWasComplete = IsWorldComplete(world);

            var r = new CompletionResult
            {
                Level = level,
                Stars = stars,
                PreviousStars = _data.GetStars(level),
                FirstCompletion = !_data.IsCompleted(level)
            };
            if (stars > r.PreviousStars)
            {
                _data.LevelStars[level] = stars;
                r.NewBest = true;
            }
            _data.TotalLevelsCompleted++;

            if (level == _data.HighestUnlockedLevel && level < _totalLevels)
            {
                _data.HighestUnlockedLevel = level + 1;
                r.UnlockedNextLevel = true;
                r.UnlockedNewArea = LevelCatalog.StartsArea(level + 1);
                int nextWorld = LevelCatalog.WorldOf(level + 1);
                if (nextWorld > _data.HighestUnlockedWorld)
                {
                    _data.HighestUnlockedWorld = nextWorld;
                    r.UnlockedNextWorld = true;
                }
            }
            r.CompletedWorld = !worldWasComplete && IsWorldComplete(world);
            Changed?.Invoke();
            return r;
        }

        public void SetCurrentWorld(int world)
        {
            if (!IsWorldUnlocked(world)) return;
            _data.CurrentWorld = world;
            Changed?.Invoke();
        }
    }
}
