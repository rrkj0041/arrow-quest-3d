using UnityEngine;

namespace ArrowQuest.Monetization
{
    public enum AdsMode
    {
        /// <summary>No ads at all.</summary>
        Disabled,
        /// <summary>Simulated in-game test ads (no SDK, no network). Default.</summary>
        SimulatedTest,
        /// <summary>Google AdMob via the official SDK. Requires ARROWQUEST_ADMOB define and the SDK.</summary>
        AdMob
    }

    /// <summary>
    /// Ad configuration. Production ad unit IDs are intentionally empty: fill them in the
    /// asset (Resources/ArrowQuest/AdsConfig) before release, never in code.
    /// While <see cref="UseTestAdUnits"/> is on, Google's public sample ad units are used.
    /// </summary>
    [CreateAssetMenu(fileName = "AdsConfig", menuName = "Arrow Quest/Ads Config")]
    public sealed class AdsConfig : ScriptableObject
    {
        public const string ResourcePath = "ArrowQuest/AdsConfig";

        // Google's documented sample ad units for Android (safe for testing).
        public const string GoogleTestRewardedAndroid = "ca-app-pub-3940256099942544/5224354917";
        public const string GoogleTestInterstitialAndroid = "ca-app-pub-3940256099942544/1033173712";
        public const string GoogleTestBannerAndroid = "ca-app-pub-3940256099942544/6300978111";

        // Disabled for the store release: the game ships without ads until a real ad network is set up.
        public AdsMode Mode = AdsMode.Disabled;
        [Tooltip("Use Google's sample ad units. Turn off only for the release build with your own IDs.")]
        public bool UseTestAdUnits = true;
        public bool EnableBanner = false; // off by default: the placeholder would cover menu buttons
        public bool EnableInterstitial = true;
        public bool EnableRewarded = true;
        [Tooltip("The one switch for the rewarded buttons (+1 life, claim x3). Off: the buttons are hidden. Turn on after the store listing is live.")]
        public bool ShowRewardedButtons = false;

        [Header("Production ad unit IDs (from your AdMob account)")]
        public string RewardedAdUnitId = "";
        public string InterstitialAdUnitId = "";
        public string BannerAdUnitId = "";

        public string Rewarded => UseTestAdUnits ? GoogleTestRewardedAndroid : RewardedAdUnitId;
        public string Interstitial => UseTestAdUnits ? GoogleTestInterstitialAndroid : InterstitialAdUnitId;
        public string Banner => UseTestAdUnits ? GoogleTestBannerAndroid : BannerAdUnitId;

        public static AdsConfig LoadOrDefault()
        {
            var c = Resources.Load<AdsConfig>(ResourcePath);
            return c != null ? c : CreateInstance<AdsConfig>();
        }
    }
}
