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
        /// <summary>Gems paid once when unlocked (claim key "achgem:ID").</summary>
        public int GemReward;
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
            new AchievementDefinition
            {
                Id = "fifty_levels", Title = "Halfway Hero", Description = "Complete 50 different levels.", CoinReward = 100, GemReward = 5,
                Condition = d => d.LevelStars.Count >= 50,
                Progress = d => (Math.Min(50, d.LevelStars.Count), 50)
            },
            new AchievementDefinition
            {
                Id = "hundred_levels", Title = "Centurion", Description = "Complete 100 different levels.", CoinReward = 200, GemReward = 10,
                Condition = d => d.LevelStars.Count >= 100,
                Progress = d => (Math.Min(100, d.LevelStars.Count), 100)
            },
            new AchievementDefinition
            {
                Id = "flawless_10", Title = "No Help Needed", Description = "Clear 10 levels with no mistakes and no power-ups.", CoinReward = 50, GemReward = 5,
                Condition = d => d.FlawlessClears >= 10,
                Progress = d => (Math.Min(10, d.FlawlessClears), 10)
            },
            new AchievementDefinition
            {
                Id = "boss_slayer", Title = "Boss Slayer", Description = "Beat 5 Boss levels.", CoinReward = 100, GemReward = 5,
                Condition = d => d.BossLevelsCleared >= 5,
                Progress = d => (Math.Min(5, d.BossLevelsCleared), 5)
            },
            new AchievementDefinition
            {
                Id = "extreme", Title = "Living on the Edge", Description = "Beat an Extreme level.", CoinReward = 60, GemReward = 3,
                Condition = d => d.ExtremeLevelsCleared >= 1,
                Progress = d => (Math.Min(1, d.ExtremeLevelsCleared), 1)
            },
            new AchievementDefinition
            {
                Id = "super_extreme", Title = "Super Extreme Champion", Description = "Beat a Super Extreme level with a single heart.", CoinReward = 150, GemReward = 10,
                Condition = d => d.SuperExtremeLevelsCleared >= 1,
                Progress = d => (Math.Min(1, d.SuperExtremeLevelsCleared), 1)
            },
            new AchievementDefinition
            {
                Id = "streak_7", Title = "Seven Day Streak", Description = "Finish the daily challenge 7 days in a row.", CoinReward = 100, GemReward = 7,
                Condition = d => d.BestDailyStreak >= 7,
                Progress = d => (Math.Min(7, d.BestDailyStreak), 7)
            },
            new AchievementDefinition
            {
                Id = "time_attack_500", Title = "Speed Demon", Description = "Score 500 points in Time Attack.", CoinReward = 80, GemReward = 5,
                Condition = d => d.TimeAttackBest >= 500,
                Progress = d => (Math.Min(500, d.TimeAttackBest), 500)
            },
            new AchievementDefinition
            {
                Id = "weekly_champion", Title = "Weekly Champion", Description = "Finish all 5 levels of a weekly event.", CoinReward = 100, GemReward = 5,
                Condition = d => d.WeeklyEventsCompleted >= 1,
                Progress = d => (Math.Min(1, d.WeeklyEventsCompleted), 1)
            },
            new AchievementDefinition
            {
                Id = "thousand_arrows", Title = "Arrow Master", Description = "Clear 1,000 arrows in total.", CoinReward = 100, GemReward = 5,
                Condition = d => d.TotalArrowsCleared >= 1000,
                Progress = d => (Math.Min(1000, d.TotalArrowsCleared), 1000)
            },
            new AchievementDefinition
            {
                Id = "star_300", Title = "Superstar", Description = "Collect 300 stars.", CoinReward = 150, GemReward = 10,
                Condition = d => d.TotalStars >= 300,
                Progress = d => (Math.Min(300, d.TotalStars), 300)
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

        private readonly ShopManager _shop;

        public AchievementManager(PlayerData data, RewardManager rewards, ShopManager shop = null)
        {
            _data = data;
            _rewards = rewards;
            _shop = shop;
        }

        /// <summary>Gems paid by the last <see cref="Evaluate"/> call.</summary>
        public int LastGems { get; private set; }

        public bool IsUnlocked(string id) => _data.Achievements.Contains(id);

        /// <summary>Unlocks every achievement whose condition is now met. Returns the newly unlocked ones.</summary>
        public List<AchievementDefinition> Evaluate()
        {
            var unlocked = new List<AchievementDefinition>();
            LastGems = 0;
            foreach (AchievementDefinition a in All)
            {
                if (_data.Achievements.Contains(a.Id) || !a.Condition(_data)) continue;
                _data.Achievements.Add(a.Id);
                _rewards?.GrantAchievement(a.Id, a.CoinReward);
                if (a.GemReward > 0 && _shop != null && _shop.EarnGems(a.GemReward, "achgem:" + a.Id) == TransactionResult.Ok) LastGems += a.GemReward;
                unlocked.Add(a);
                Unlocked?.Invoke(a);
            }
            return unlocked;
        }
    }
}
