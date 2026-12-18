using System;
using ArrowQuest.Data;

namespace ArrowQuest.Economy
{
    public enum DailyClaimResult
    {
        Ok,
        AlreadyClaimedToday,
        ClockMovedBackwards
    }

    /// <summary>
    /// Once-per-calendar-day login reward with a 7-day streak. Missing a day resets the
    /// streak. If the device clock is set before the last claim date, nothing can be claimed
    /// (blocks the classic "change the date" exploit).
    /// </summary>
    public sealed class DailyRewardManager
    {
        private readonly PlayerData _data;
        private readonly CurrencyManager _currency;
        private readonly EconomyConfig _config;
        private readonly IClock _clock;

        public DailyRewardManager(PlayerData data, CurrencyManager currency, EconomyConfig config, IClock clock)
        {
            _data = data;
            _currency = currency;
            _config = config;
            _clock = clock;
        }

        private bool TryGetLastClaim(out DateTime last) => DateKeys.TryParse(_data.DailyRewardLastClaimDate, out last);

        public bool CanClaim
        {
            get
            {
                if (!TryGetLastClaim(out DateTime last)) return true;
                return _clock.Now.Date > last.Date;
            }
        }

        /// <summary>The streak day (1-based) that the next claim would be.</summary>
        public int NextStreakDay
        {
            get
            {
                if (!TryGetLastClaim(out DateTime last)) return 1;
                double days = (_clock.Now.Date - last.Date).TotalDays;
                if (days <= 0) return Math.Max(1, _data.DailyRewardStreak); // already claimed today
                if (days == 1) return _data.DailyRewardStreak % _config.DailyRewards.Length + 1;
                return 1; // streak broken
            }
        }

        public int NextRewardAmount => _config.GetDailyReward(NextStreakDay);

        public DailyClaimResult Claim(out int amount)
        {
            amount = 0;
            DateTime today = _clock.Now.Date;
            if (TryGetLastClaim(out DateTime last))
            {
                if (today < last.Date) return DailyClaimResult.ClockMovedBackwards;
                if (today == last.Date) return DailyClaimResult.AlreadyClaimedToday;
            }

            int day = NextStreakDay;
            string key = "daily:" + DateKeys.ToKey(today);
            amount = _config.GetDailyReward(day);
            // Record the claim before paying, so listeners of the balance change (the menu's "!" badge)
            // already see today's reward as claimed. Rolled back if the payment is refused.
            int prevStreak = _data.DailyRewardStreak;
            string prevDate = _data.DailyRewardLastClaimDate;
            _data.DailyRewardStreak = day;
            _data.DailyRewardLastClaimDate = DateKeys.ToKey(today);
            TransactionResult tr = _currency.Earn(amount, CoinSource.DailyReward, key);
            if (tr == TransactionResult.AlreadyClaimed)
            {
                _data.DailyRewardStreak = prevStreak;
                _data.DailyRewardLastClaimDate = prevDate;
                amount = 0;
                return DailyClaimResult.AlreadyClaimedToday;
            }
            return DailyClaimResult.Ok;
        }
    }
}
