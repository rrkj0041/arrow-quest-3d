using System;

namespace ArrowQuest.Economy
{
    /// <summary>All tunable economy numbers. Serializable so a Unity ScriptableObject can expose it.</summary>
    [Serializable]
    public sealed class EconomyConfig
    {
        public int StartingCoins = 100;
        public int HintCost = 25;
        public int FreeHintsOnTutorialLevels = 99;
        public int RewardedAdCoins = 50;
        public int MaxRewardedAdsPerDay = 5;
        public int DailyChallengeReward = 100;
        /// <summary>Daily login rewards for streak day 1..N; the last value repeats.</summary>
        public int[] DailyRewards = { 20, 30, 40, 50, 60, 80, 150 };
        /// <summary>Upper bound of a single legitimate grant per source (transaction validation).</summary>
        public int MaxSingleGrant = 1000;

        public int GetDailyReward(int streakDay)
        {
            if (DailyRewards == null || DailyRewards.Length == 0) return 0;
            int idx = Math.Max(1, streakDay) - 1;
            if (idx >= DailyRewards.Length) idx = DailyRewards.Length - 1;
            return DailyRewards[idx];
        }
    }
}
