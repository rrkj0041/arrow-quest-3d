using ArrowQuest.Progression;
using ArrowQuest.Snake;

namespace ArrowQuest.Economy
{
    /// <summary>What a level completion pays out.</summary>
    public struct RewardBreakdown
    {
        public int BaseCoins;
        public int TwoStarCoins;
        public int ThreeStarCoins;
        public int WorldCoins;
        public int Stars;
        public bool FirstCompletion;
        public int Total => BaseCoins + TwoStarCoins + ThreeStarCoins + WorldCoins;
    }

    /// <summary>
    /// Calculates and grants rewards. Each reward has a one-time claim key, so replaying a
    /// level (or a duplicated UI callback) can never pay twice:
    ///  - "level:N:complete"   base coins (one-star reward), first completion only
    ///  - "level:N:star2"      bonus the first time 2+ stars are earned
    ///  - "level:N:star3"      bonus the first time 3 stars are earned
    ///  - "world:W:complete"   world completion reward
    ///  - "world:W:chest:K"    star milestone chests on the world map
    ///  - "challenge:DATE"     daily challenge
    ///  - "achievement:ID"     achievement rewards
    /// Replaying a level for a better rating still pays the star bonuses that were not yet claimed.
    /// </summary>
    public sealed class RewardManager
    {
        public const int WorldCompletionReward = 500;
        /// <summary>Stars needed in a world for each milestone chest, and the coins inside.</summary>
        public static readonly int[] ChestStars = { 30, 120, 270 };   // per world (a 100-level world has 300 stars)
        public static readonly int[] ChestCoins = { 100, 250, 500 };

        private readonly CurrencyManager _currency;
        private readonly EconomyConfig _config;

        public RewardManager(CurrencyManager currency, EconomyConfig config)
        {
            _currency = currency;
            _config = config;
        }

        public static string CompleteKey(int level) => "level:" + level + ":complete";
        public static string TwoStarKey(int level) => "level:" + level + ":star2";
        public static string ThreeStarKey(int level) => "level:" + level + ":star3";
        public static string DoubleKey(int level) => "level:" + level + ":double";
        public static string WorldKey(int world) => "world:" + world + ":complete";
        public static string ChestKey(int world, int chest) => "world:" + world + ":chest:" + chest;
        public static string DailyChallengeKey(string dateKey) => "challenge:" + dateKey;
        public static string AchievementKey(string id) => "achievement:" + id;

        /// <summary>Pure calculation (does not grant). Used for UI previews and tests.</summary>
        public RewardBreakdown Calculate(LevelDefinition level, int stars, bool completedWorld = false, bool replay = false)
        {
            var r = new RewardBreakdown { Stars = stars };
            int n = level.Number;
            if (n <= 0) return r; // daily challenge pays through GrantDailyChallenge
            if (replay || !_currency.IsClaimed(CompleteKey(n)))
            {
                // Special levels (Hard ... Super Extreme, Boss) multiply the first-clear reward.
                r.BaseCoins = level.CoinReward * LevelTags.CoinMultiplier(LevelTags.Of(n));
                r.FirstCompletion = true;
            }
            if (stars >= 2 && level.TwoStarBonus > 0 && (replay || !_currency.IsClaimed(TwoStarKey(n)))) r.TwoStarCoins = level.TwoStarBonus;
            if (stars >= 3 && level.ThreeStarBonus > 0 && (replay || !_currency.IsClaimed(ThreeStarKey(n)))) r.ThreeStarCoins = level.ThreeStarBonus;
            if (completedWorld && level.WorldIndex >= 0 && !_currency.IsClaimed(WorldKey(level.WorldIndex))) r.WorldCoins = WorldCompletionReward;
            return r;
        }

        /// <summary>Calculates and grants. Returns what was actually granted.</summary>
        public RewardBreakdown GrantLevelReward(LevelDefinition level, int stars, bool completedWorld = false, bool replay = false)
        {
            RewardBreakdown r = Calculate(level, stars, completedWorld, replay);
            int n = level.Number;
            if (r.BaseCoins > 0 && _currency.Earn(r.BaseCoins, CoinSource.LevelComplete, replay ? null : CompleteKey(n)) != TransactionResult.Ok) r.BaseCoins = 0;
            if (r.TwoStarCoins > 0 && _currency.Earn(r.TwoStarCoins, CoinSource.StarBonus, replay ? null : TwoStarKey(n)) != TransactionResult.Ok) r.TwoStarCoins = 0;
            if (r.ThreeStarCoins > 0 && _currency.Earn(r.ThreeStarCoins, CoinSource.StarBonus, replay ? null : ThreeStarKey(n)) != TransactionResult.Ok) r.ThreeStarCoins = 0;
            if (r.WorldCoins > 0 && _currency.Earn(r.WorldCoins, CoinSource.WorldComplete, WorldKey(level.WorldIndex)) != TransactionResult.Ok) r.WorldCoins = 0;
            return r;
        }

        public bool IsChestClaimed(int world, int chest) => _currency.IsClaimed(ChestKey(world, chest));

        public TransactionResult ClaimChest(int world, int chest, int starsInWorld)
        {
            if (chest < 0 || chest >= ChestStars.Length) return TransactionResult.InvalidAmount;
            if (starsInWorld < ChestStars[chest]) return TransactionResult.NotEligible;
            return _currency.Earn(ChestCoins[chest], CoinSource.Milestone, ChestKey(world, chest));
        }

        /// <summary>Doubles a level's base reward after a completed rewarded ad. Once per level.</summary>
        public TransactionResult GrantDoubleReward(LevelDefinition level)
        {
            if (level.CoinReward <= 0) return TransactionResult.InvalidAmount;
            return _currency.Earn(level.CoinReward, CoinSource.DoubleReward, DoubleKey(level.Number));
        }

        public int DailyChallengeAmount => _config.DailyChallengeReward;

        public TransactionResult GrantDailyChallenge(string dateKey) => GrantDailyChallenge(dateKey, _config.DailyChallengeReward);

        /// <summary>Daily challenge pay-out including the streak bonus.</summary>
        public TransactionResult GrantDailyChallenge(string dateKey, int coins) =>
            _currency.Earn(coins, CoinSource.DailyChallenge, DailyChallengeKey(dateKey));

        /// <summary>One-time coins for a weekly event level (key "weekly:WEEK:INDEX").</summary>
        public TransactionResult GrantWeekly(string claimKey, int coins) => _currency.Earn(coins, CoinSource.Milestone, claimKey);

        /// <summary>Time Attack coins (no claim key: every run pays by score).</summary>
        public TransactionResult GrantTimeAttack(int coins) => coins <= 0 ? TransactionResult.InvalidAmount : _currency.Earn(coins, CoinSource.Milestone);

        public TransactionResult GrantAchievement(string id, int coins) =>
            coins <= 0 ? TransactionResult.InvalidAmount : _currency.Earn(coins, CoinSource.Achievement, AchievementKey(id));
    }
}
