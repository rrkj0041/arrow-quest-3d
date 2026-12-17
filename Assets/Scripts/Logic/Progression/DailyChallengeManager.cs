using ArrowQuest.Data;
using ArrowQuest.Economy;

namespace ArrowQuest.Progression
{
    /// <summary>
    /// One special puzzle per calendar day, generated from the date (same puzzle for every
    /// player on that date). Finishing it pays once per day through a claim key.
    /// </summary>
    public sealed class DailyChallengeManager
    {
        private readonly PlayerData _data;
        private readonly RewardManager _rewards;
        private readonly IClock _clock;

        public DailyChallengeManager(PlayerData data, RewardManager rewards, IClock clock)
        {
            _data = data;
            _rewards = rewards;
            _clock = clock;
        }

        public string TodayKey => DateKeys.ToKey(_clock.Now);
        public bool CompletedToday => _data.DailyChallengeLastCompletedDate == TodayKey;

        public LevelDefinition Today()
        {
            var d = _clock.Now.Date;
            return LevelCatalog.BuildDaily(d.Year, d.Month, d.Day);
        }

        /// <summary>Records completion; returns the coins granted (0 if already claimed today).</summary>
        public int Complete()
        {
            string key = TodayKey;
            bool first = _data.DailyChallengeLastCompletedDate != key;
            _data.DailyChallengeLastCompletedDate = key;
            if (first) _data.DailyChallengesCompleted++;
            TransactionResult r = _rewards.GrantDailyChallenge(key);
            return r == TransactionResult.Ok ? _rewards.DailyChallengeAmount : 0;
        }
    }
}
