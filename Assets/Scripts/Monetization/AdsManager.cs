using System;
using ArrowQuest.Data;
using UnityEngine;

namespace ArrowQuest.Monetization
{
    /// <summary>
    /// Single entry point for ads. Enforces <see cref="AdFrequencyPolicy"/> (never during
    /// active gameplay, interstitial cooldowns, daily rewarded cap) before asking the
    /// provider, and only reports a reward when the provider confirms completion.
    /// </summary>
    public sealed class AdsManager : MonoBehaviour
    {
        private IAdsProvider _provider = new NoAdsProvider();
        private AdFrequencyPolicy _policy;
        private AdsConfig _config;
        private bool _bannerVisible;

        // Default to the most restrictive context: no ads until the game says otherwise.
        public AdPlacementContext Context { get; private set; } = AdPlacementContext.ActiveGameplay;
        public string ProviderName => _provider.Name;
        public bool IsShowingAd { get; private set; }

        public event Action<bool> AdVisibilityChanged; // true while a fullscreen ad is up
        public event Action Changed;                   // persist frequency bookkeeping

        public void Initialize(AdsConfig config, PlayerData data, AdFrequencyConfig frequency, IClock clock, IAdsProvider provider)
        {
            _config = config;
            _policy = new AdFrequencyPolicy(data, frequency, clock);
            _provider = provider ?? new NoAdsProvider();
            _provider.Initialize(ok =>
            {
                Debug.Log($"[ArrowQuest] Ads provider '{_provider.Name}' initialized: {ok}");
                if (!ok) return;
                if (_config.EnableRewarded) _provider.LoadRewarded();
                if (_config.EnableInterstitial) _provider.LoadInterstitial();
                RefreshBanner();
            });
        }

        /// <summary>Creates the provider selected in AdsConfig.</summary>
        public static IAdsProvider CreateProvider(AdsConfig config, Transform overlayParent)
        {
            switch (config.Mode)
            {
                case AdsMode.SimulatedTest:
                    return new TestAdsProvider(overlayParent);
                case AdsMode.AdMob:
#if ARROWQUEST_ADMOB
                    return new AdMobAdsProvider(config);
#else
                    Debug.LogWarning("[ArrowQuest] AdsMode is AdMob but the ARROWQUEST_ADMOB define / Google Mobile Ads SDK is missing. Ads disabled.");
                    return new NoAdsProvider();
#endif
                default:
                    return new NoAdsProvider();
            }
        }

        public void SetContext(AdPlacementContext context)
        {
            Context = context;
            RefreshBanner();
        }

        private void RefreshBanner()
        {
            if (_policy == null) return;
            bool want = _config.EnableBanner && _policy.CanShowBanner(Context) && _provider.IsInitialized;
            if (want && !_bannerVisible) _provider.ShowBanner();
            if (!want && _bannerVisible) _provider.HideBanner();
            _bannerVisible = want;
        }

        public void NotifyLevelCompleted()
        {
            _policy?.OnLevelCompleted();
            Changed?.Invoke();
        }

        public bool CanShowRewarded =>
            _config != null && _config.EnableRewarded && _policy != null && _policy.CanShowRewarded(Context) && _provider.IsRewardedReady && !IsShowingAd;

        /// <summary>True when the rewarded buttons (+1 life, claim x3) should be drawn at all.</summary>
        public bool RewardedButtonsVisible =>
            _config != null && _config.ShowRewardedButtons && _config.EnableRewarded && _config.Mode != AdsMode.Disabled;

        public int RewardedRemainingToday => _policy?.RewardedRemainingToday ?? 0;

        /// <summary>Shows a rewarded ad. <paramref name="onReward"/> receives true only if the reward was earned.</summary>
        public void ShowRewarded(Action<bool> onReward)
        {
            if (!CanShowRewarded)
            {
                onReward?.Invoke(false);
                return;
            }
            SetShowing(true);
            _provider.ShowRewarded(result =>
            {
                SetShowing(false);
                bool earned = result == AdResult.Completed;
                if (earned) _policy.OnRewardedCompleted();
                Changed?.Invoke();
                _provider.LoadRewarded();
                onReward?.Invoke(earned);
            });
        }

        /// <summary>Shows an interstitial if the frequency policy allows it, then calls <paramref name="onDone"/>.</summary>
        public void MaybeShowInterstitial(Action onDone)
        {
            bool allowed = _config != null && _config.EnableInterstitial && _policy != null &&
                           _policy.CanShowInterstitial(Context) && _provider.IsInterstitialReady && !IsShowingAd;
            if (!allowed)
            {
                onDone?.Invoke();
                return;
            }
            SetShowing(true);
            _provider.ShowInterstitial(result =>
            {
                SetShowing(false);
                if (result == AdResult.Completed || result == AdResult.Skipped) _policy.OnInterstitialShown();
                Changed?.Invoke();
                _provider.LoadInterstitial();
                onDone?.Invoke();
            });
        }

        private void SetShowing(bool showing)
        {
            IsShowingAd = showing;
            AdVisibilityChanged?.Invoke(showing);
        }
    }
}
