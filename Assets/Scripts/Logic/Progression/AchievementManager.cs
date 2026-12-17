using System;
using System.Collections.Generic;
using ArrowQuest.Data;
using ArrowQuest.Economy;

namespace ArrowQuest.Progression
{
    public sealed class AchievementDefinition
    {
        public string Id;
        public string Title;
        public string Description;
        public int CoinReward;
        public Func<PlayerData, bool> Condition;
        /// <summary>Progress (current, target) for the achievements screen.</summary>
        public Func<PlayerData, (int current, int target)> Progress;
    }

    /// <summary>
    /// Data-driven achievements evaluated against the saved stats after every level.
    /// Unlocking stores the id in PlayerData.Achievements and grants the coin reward once
    /// (claim key "achievement:ID").
    /// </summary>
    public sealed class AchievementManager
    {
        public static readonly List<AchievementDefinition> All = new List<AchievementDefinition>
        {
            new AchievementDefinition
            {
                Id = "first_puzzle", Title = "First Puzzle", Description = "Clear your first level.", CoinReward = 20,
                Condition = d => d.TotalLevelsCompleted >= 1,
                Progress = d => (Math.Min(1, d.TotalLevelsCompleted), 1)
            },
            new AchievementDefinition
            {
                Id = "ten_levels", Title = "Trailblazer", Description = "Complete 10 different levels.", CoinReward = 50,
                Condition = d => d.LevelStars.Count >= 10,
                Progress = d => (Math.Min(10, d.LevelStars.Count), 10)
            },
            new AchievementDefinition
            {
                Id = "perfect", Title = "Perfect Three Stars", Description = "Earn three stars on any level.", CoinReward = 30,
                Condition = d => d.ThreeStarLevels >= 1,
                Progress = d => (Math.Min(1, d.ThreeStarLevels), 1)
            },
            new AchievementDefinition
            {
                Id = "hundred_arrows", Title = "Hundred Arrows", Description = "Clear 100 arrows in total.", CoinReward = 50,
                Condition = d => d.TotalArrowsCleared >= 100,
                Progress = d => (Math.Min(100, d.TotalArrowsCleared), 100)
            },
            new AchievementDefinition
            {
                Id = "snow_valley", Title = "Snow Valley Hero", Description = "Complete every level in Snow Valley.", CoinReward = 100,
                Condition = d => CountCompleted(d, 1, LevelCatalog.LastLevelOfWorld(0)) >= LevelCatalog.LevelsInWorld(0),
                Progress = d => (CountCompleted(d, 1, LevelCatalog.LastLevelOfWorld(0)), LevelCatalog.LevelsInWorld(0))
            },
            new AchievementDefinition
            {
                Id = "star_collector", Title = "Star Collector", Description = "Collect 50 stars.", CoinReward = 75,
                Condition = d => d.TotalStars >= 50,
                Progress = d => (Math.Min(50, d.TotalStars), 50)
            },
            new AchievementDefinition
            {
                Id = "daily_challenger", Title = "Daily Challenger", Description = "Finish a daily challenge.", CoinReward = 40,
                Condition = d => d.DailyChallengesCompleted >= 1,
                Progress = d => (Math.Min(1, d.DailyChallengesCompleted), 1)
            },
        };

        private static int CountCompleted(PlayerData d, int from, int to)
        {
            int c = 0;
            for (int n = from; n <= to; n++) if (d.IsCompleted(n)) c++;
            return c;
        }

        private readonly PlayerData _data;
        private readonly RewardManager _rewards;

        public event Action<AchievementDefinition> Unlocked;

        public AchievementManager(PlayerData data, RewardManager rewards)
        {
            _data = data;
            _rewards = rewards;
        }

        public bool IsUnlocked(string id) => _data.Achievements.Contains(id);

        /// <summary>Unlocks every achievement whose condition is now met. Returns the newly unlocked ones.</summary>
        public List<AchievementDefinition> Evaluate()
        {
            var unlocked = new List<AchievementDefinition>();
            foreach (AchievementDefinition a in All)
            {
                if (_data.Achievements.Contains(a.Id) || !a.Condition(_data)) continue;
                _data.Achievements.Add(a.Id);
                _rewards?.GrantAchievement(a.Id, a.CoinReward);
                unlocked.Add(a);
                Unlocked?.Invoke(a);
            }
            return unlocked;
        }
    }
}
