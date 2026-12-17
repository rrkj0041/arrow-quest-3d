using System;

namespace ArrowQuest.Monetization
{
    public enum AdResult
    {
        Completed,   // rewarded: user earned the reward; interstitial: closed normally
        Skipped,     // rewarded closed early: no reward
        NotReady,
        Failed
    }

    /// <summary>
    /// Abstraction over an ad network SDK. Gameplay code only talks to AdsManager, which
    /// talks to an IAdsProvider, so ads can be swapped or enabled later without touching
    /// gameplay logic.
    /// </summary>
    public interface IAdsProvider
    {
        string Name { get; }
        bool IsInitialized { get; }
        void Initialize(Action<bool> onComplete);

        bool IsRewardedReady { get; }
        void LoadRewarded();
        void ShowRewarded(Action<AdResult> onFinished);

        bool IsInterstitialReady { get; }
        void LoadInterstitial();
        void ShowInterstitial(Action<AdResult> onFinished);

        void ShowBanner();
        void HideBanner();
    }

    /// <summary>Provider used when ads are disabled: nothing is ever shown.</summary>
    public sealed class NoAdsProvider : IAdsProvider
    {
        public string Name => "None";
        public bool IsInitialized => true;
        public void Initialize(Action<bool> onComplete) => onComplete?.Invoke(true);
        public bool IsRewardedReady => false;
        public void LoadRewarded() { }
        public void ShowRewarded(Action<AdResult> onFinished) => onFinished?.Invoke(AdResult.NotReady);
        public bool IsInterstitialReady => false;
        public void LoadInterstitial() { }
        public void ShowInterstitial(Action<AdResult> onFinished) => onFinished?.Invoke(AdResult.NotReady);
        public void ShowBanner() { }
        public void HideBanner() { }
    }
}
