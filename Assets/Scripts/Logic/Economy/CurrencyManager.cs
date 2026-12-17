using System;
using ArrowQuest.Data;

namespace ArrowQuest.Economy
{
    public enum CoinSource
    {
        LevelComplete,
        StarBonus,
        DailyReward,
        DailyChallenge,
        RewardedAd,
        DoubleReward,
        WorldComplete,
        Milestone,
        Achievement,
        Debug
    }

    public enum SpendReason
    {
        Hint,
        Other
    }

    public enum TransactionResult
    {
        Ok,
        InvalidAmount,
        AlreadyClaimed,
        InsufficientFunds,
        ExceedsLimit,
        NotEligible
    }

    /// <summary>
    /// The only class allowed to change the coin balance. Every grant is validated
    /// (positive, below a per-transaction cap, optional one-time claim key) so the UI cannot
    /// mint coins by calling it repeatedly. Persisting is delegated via <see cref="Changed"/>.
    /// </summary>
    public sealed class CurrencyManager
    {
        private readonly PlayerData _data;
        private readonly EconomyConfig _config;

        public event Action<long, long> BalanceChanged; // (old, new)
        public event Action Changed;                    // request to persist

        public CurrencyManager(PlayerData data, EconomyConfig config)
        {
            _data = data ?? throw new ArgumentNullException(nameof(data));
            _config = config ?? throw new ArgumentNullException(nameof(config));
        }

        public long Balance => _data.Coins;

        public bool CanAfford(int amount) => amount >= 0 && _data.Coins >= amount;

        public bool IsClaimed(string claimKey) => !string.IsNullOrEmpty(claimKey) && _data.ClaimedRewards.Contains(claimKey);

        /// <param name="claimKey">If not null, the grant succeeds only once per key, ever.</param>
        public TransactionResult Earn(int amount, CoinSource source, string claimKey = null)
        {
            if (amount <= 0) return TransactionResult.InvalidAmount;
            if (amount > _config.MaxSingleGrant && source != CoinSource.Debug) return TransactionResult.ExceedsLimit;
            if (!string.IsNullOrEmpty(claimKey) && _data.ClaimedRewards.Contains(claimKey)) return TransactionResult.AlreadyClaimed;

            long old = _data.Coins;
            long next = old + amount;
            if (next > SaveSystem.MaxCoins) next = SaveSystem.MaxCoins;
            _data.Coins = next;
            if (!string.IsNullOrEmpty(claimKey)) _data.ClaimedRewards.Add(claimKey);
            BalanceChanged?.Invoke(old, next);
            Changed?.Invoke();
            return TransactionResult.Ok;
        }

        public TransactionResult Spend(int amount, SpendReason reason)
        {
            if (amount <= 0) return TransactionResult.InvalidAmount;
            if (_data.Coins < amount) return TransactionResult.InsufficientFunds;
            long old = _data.Coins;
            _data.Coins -= amount;
            BalanceChanged?.Invoke(old, _data.Coins);
            Changed?.Invoke();
            return TransactionResult.Ok;
        }
    }
}
