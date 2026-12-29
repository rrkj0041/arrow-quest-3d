using System;
using ArrowQuest.Data;
using ArrowQuest.Economy;

namespace ArrowQuest.Progression
{
    /// <summary>What finishing today's daily challenge paid.</summary>
    public struct DailyChallengeResult
    {
        public int Coins;
        public int Gems;
        /// <summary>Days in a row, including today.</summary>
        public int Streak;
        /// <summary>Extra coins from the streak (already inside <see cref="Coins"/>).</summary>
        public int StreakBonusCoins;
        public bool FirstToday;
        /// <summary>Streak freezes spent to cover missed days.</summary>
        public int FreezesUsed;
    }

    /// <summary>
    /// One special puzzle per calendar day, generated from the date (same puzzle for every
    /// player on that date). Finishing it pays once per day through a claim key: coins plus a
    /// streak bonus (+20 per day in a row, up to day 7), 2 gems, and 5 more gems on every 7th
    /// day of a streak. Missing a day resets the streak unless streak freezes (bought in the shop) cover it.
    /// </summary>
    public sealed class DailyChallengeManager
    {
        public const int StreakCoinStep = 20;
        public const int StreakCap = 7;
        public const int DailyGems = 2;
        public const int WeekStreakGems = 5;

        private readonly PlayerData _data;
        private readonly RewardManager _rewards;
        private readonly IClock _clock;
        private readonly ShopManager _shop;

        public DailyChallengeManager(PlayerData data, RewardManager rewards, IClock clock, ShopManager shop = null)
        {
            _data = data;
            _rewards = rewards;
            _clock = clock;
            _shop = shop;
        }

        public string TodayKey => DateKeys.ToKey(_clock.Now);
        public bool CompletedToday => _data.DailyChallengeLastCompletedDate == TodayKey;

        /// <summary>The streak as it stands now (0 if yesterday was missed).</summary>
        public int CurrentStreak
        {
            get
            {
                if (CompletedToday) return _data.DailyChallengeStreak;
                return PlayedYesterday ? _data.DailyChallengeStreak : 0;
            }
        }

        /// <summary>Days since the last completed daily (0 = today, -1 = never or unreadable).</summary>
        private int GapDays =>
            DateKeys.TryParse(_data.DailyChallengeLastCompletedDate, out DateTime last) ? (int)(_clock.Now.Date - last.Date).TotalDays : -1;

        /// <summary>Missed days that streak freezes would cover (0 if none are needed or there are not enough).</summary>
        private int FreezesNeeded
        {
            get
            {
                int missed = GapDays - 1;
                return missed >= 1 && missed <= _data.StreakFreezes ? missed : 0;
            }
        }

        /// <summary>True if the streak is still alive: played yesterday, or the missed days are covered by freezes.</summary>
        private bool PlayedYesterday => GapDays == 1 || FreezesNeeded > 0;

        public LevelDefinition Today()
        {
            var d = _clock.Now.Date;
            return LevelCatalog.BuildDaily(d.Year, d.Month, d.Day);
        }

        /// <summary>Board level number used to generate today's daily board.</summary>
        public int TodayBoardSeed
        {
            get
            {
                DateTime d = _clock.Now.Date;
                return 150 + (d.Year * 372 + d.Month * 31 + d.Day) % 700;
            }
        }

        private int DayNumber { get { DateTime d = _clock.Now.Date; return d.Year * 372 + d.Month * 31 + d.Day; } }

        /// <summary>Object of the day (sample look: the board is cut from its outline).</summary>
        public string TodayObject => Snake.SnakeGenerator.DailyObjects[DayNumber % Snake.SnakeGenerator.DailyObjects.Length];

        /// <summary>Normal-level board size for today (about levels 30 to 90).</summary>
        public int TodayBoardLevel => 30 + (DayNumber * 7) % 61;

        /// <summary>Coins today pays when cleared (streak bonus included).</summary>
        public int TodayCoins => CoinsForStreak(_rewards.DailyChallengeAmount, CompletedToday ? _data.DailyChallengeStreak : CurrentStreak + 1);

        public static int CoinsForStreak(int baseCoins, int streak) => baseCoins + StreakCoinStep * (Math.Min(Math.Max(1, streak), StreakCap) - 1);

        public static int GemsForStreak(int streak) => DailyGems + (streak > 0 && streak % StreakCap == 0 ? WeekStreakGems : 0);

        /// <summary>Records completion and pays (nothing extra if today was already claimed).</summary>
        public DailyChallengeResult Complete()
        {
            string key = TodayKey;
            var result = new DailyChallengeResult();
            bool first = _data.DailyChallengeLastCompletedDate != key;
            if (first)
            {
                int freezes = FreezesNeeded;
                if (freezes > 0)
                {
                    _data.StreakFreezes -= freezes;
                    result.FreezesUsed = freezes;
                }
                _data.DailyChallengeStreak = PlayedYesterday || freezes > 0 ? _data.DailyChallengeStreak + 1 : 1;
                if (_data.DailyChallengeStreak > _data.BestDailyStreak) _data.BestDailyStreak = _data.DailyChallengeStreak;
                _data.DailyChallengeLastCompletedDate = key;
                _data.DailyChallengesCompleted++;
            }
            result.FirstToday = first;
            result.Streak = _data.DailyChallengeStreak;
            int coins = CoinsForStreak(_rewards.DailyChallengeAmount, result.Streak);
            if (_rewards.GrantDailyChallenge(key, coins) == TransactionResult.Ok)
            {
                result.Coins = coins;
                result.StreakBonusCoins = coins - _rewards.DailyChallengeAmount;
                int gems = GemsForStreak(result.Streak);
                if (_shop != null && _shop.EarnGems(gems, "challengegems:" + key) == TransactionResult.Ok) result.Gems = gems;
            }
            return result;
        }
    }
}
