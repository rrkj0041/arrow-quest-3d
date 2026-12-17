using System;
using ArrowQuest.Data;

namespace ArrowQuest.Monetization
{
    public enum AdPlacementContext
    {
        MainMenu,
        LevelSelect,
        ActiveGameplay,
        LevelComplete,
        LevelFailed,
        Settings
    }

    /// <summary>Frequency limits for ads. Serializable so it can be tuned from a ScriptableObject.</summary>
    [Serializable]
    public sealed class AdFrequencyConfig
    {
        /// <summary>No interstitial before the player has completed this many levels in total.</summary>
        public int FirstInterstitialAfterLevel = 8;
        /// <summary>Minimum completed levels between two interstitials.</summary>
        public int LevelsBetweenInterstitials = 4;
        /// <summary>Minimum seconds between two interstitials.</summary>
        public int SecondsBetweenInterstitials = 180;
        public int MaxRewardedPerDay = 5;
    }

    /// <summary>
    /// Pure rules deciding when an ad may be shown. Never during active gameplay, never after
    /// every level, with level-count and time cooldowns, and a daily cap on rewarded ads.
    /// </summary>
    public sealed class AdFrequencyPolicy
    {
        private readonly PlayerData _data;
        private readonly AdFrequencyConfig _config;
        private readonly IClock _clock;

        public AdFrequencyPolicy(PlayerData data, AdFrequencyConfig config, IClock clock)
        {
            _data = data;
            _config = config;
            _clock = clock;
        }

        public static bool IsAdAllowedIn(AdPlacementContext context) => context != AdPlacementContext.ActiveGameplay;

        public void OnLevelCompleted() => _data.LevelsSinceInterstitial++;

        public bool CanShowInterstitial(AdPlacementContext context)
        {
            if (context != AdPlacementContext.LevelComplete) return false; // only between levels
            if (_data.TotalLevelsCompleted < _config.FirstInterstitialAfterLevel) return false;
            if (_data.LevelsSinceInterstitial < _config.LevelsBetweenInterstitials) return false;
            long now = DateKeys.ToUnixSeconds(_clock.Now);
            if (_data.LastInterstitialUnixSeconds > 0 && now - _data.LastInterstitialUnixSeconds < _config.SecondsBetweenInterstitials)
                return false;
            return true;
        }

        public void OnInterstitialShown()
        {
            _data.LevelsSinceInterstitial = 0;
            _data.LastInterstitialUnixSeconds = DateKeys.ToUnixSeconds(_clock.Now);
        }

        private void RollDay()
        {
            string today = DateKeys.ToKey(_clock.Now);
            if (_data.RewardedAdsDate != today)
            {
                _data.RewardedAdsDate = today;
                _data.RewardedAdsWatchedToday = 0;
            }
        }

        public int RewardedRemainingToday
        {
            get
            {
                RollDay();
                return Math.Max(0, _config.MaxRewardedPerDay - _data.RewardedAdsWatchedToday);
            }
        }

        public bool CanShowRewarded(AdPlacementContext context) =>
            IsAdAllowedIn(context) && RewardedRemainingToday > 0;

        public void OnRewardedCompleted()
        {
            RollDay();
            _data.RewardedAdsWatchedToday++;
        }

        public bool CanShowBanner(AdPlacementContext context) =>
            context == AdPlacementContext.MainMenu || context == AdPlacementContext.LevelSelect;
    }
}
