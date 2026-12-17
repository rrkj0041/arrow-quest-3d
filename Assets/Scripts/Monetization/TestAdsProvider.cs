using System;
using System.Collections;
using ArrowQuest.UI;
using ArrowQuest.Visuals;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ArrowQuest.Monetization
{
    /// <summary>
    /// Test-mode ads with no SDK and no network: shows a clearly labelled in-game
    /// "TEST AD (simulated)" overlay with a countdown, and a placeholder banner bar.
    /// Lets you verify placement, frequency caps and reward flow before AdMob is set up.
    /// It is NOT a real ad and earns nothing.
    /// </summary>
    public sealed class TestAdsProvider : IAdsProvider
    {
        private readonly Transform _parent;
        private Canvas _canvas;
        private RectTransform _fullscreen;
        private TextMeshProUGUI _title;
        private TextMeshProUGUI _countdown;
        private UIButton _close;
        private RectTransform _banner;
        private AdRunner _runner;
        private Action<AdResult> _pending;
        private bool _rewarded;
        private bool _completed;

        public TestAdsProvider(Transform parent)
        {
            _parent = parent;
        }

        public string Name => "Simulated test ads";
        public bool IsInitialized { get; private set; }
        public bool IsRewardedReady => IsInitialized;
        public bool IsInterstitialReady => IsInitialized;

        public void Initialize(Action<bool> onComplete)
        {
            var go = new GameObject("TestAdsCanvas", typeof(RectTransform));
            go.transform.SetParent(_parent, false);
            _canvas = go.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 500;
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = UITheme.ReferenceResolution;
            scaler.matchWidthOrHeight = 0.5f;
            go.AddComponent<GraphicRaycaster>();
            _runner = go.AddComponent<AdRunner>();

            // Banner placeholder (bottom of menus only).
            _banner = UIFactory.Rect("TestBanner", go.transform);
            UIFactory.Place(_banner, new Vector2(0.5f, 0f), new Vector2(0f, 0f), new Vector2(1080f, 110f), new Vector2(0.5f, 0f));
            Image bb = UIFactory.Image(_banner, "Bg", null, new Color(0.1f, 0.1f, 0.1f, 0.85f));
            UIFactory.Stretch(bb.rectTransform);
            TextMeshProUGUI bt = UIFactory.Text(_banner, "TEST BANNER (simulated ad placement)", 32f, new Color(1f, 1f, 1f, 0.8f));
            UIFactory.Stretch(bt.rectTransform);
            _banner.gameObject.SetActive(false);

            // Fullscreen overlay.
            _fullscreen = UIFactory.Rect("TestFullscreen", go.transform);
            UIFactory.Stretch(_fullscreen);
            Image bg = UIFactory.Image(_fullscreen, "Bg", null, Color.white);
            UIFactory.Stretch(bg.rectTransform);
            bg.gameObject.AddComponent<UIGradient>().Set(new Color(0.15f, 0.15f, 0.2f), new Color(0.02f, 0.02f, 0.05f));
            bg.raycastTarget = true;
            _title = UIFactory.Heading(_fullscreen, "TEST AD (simulated)", UITheme.FontTitle, Color.white);
            UIFactory.Place(_title.rectTransform, new Vector2(0.5f, 0.6f), Vector2.zero, new Vector2(1000f, 140f));
            TextMeshProUGUI note = UIFactory.Text(_fullscreen, "No real advertisement is shown in test mode.\nConfigure AdMob in AdsConfig to enable real ads.", 34f, new Color(1f, 1f, 1f, 0.75f), TextAlignmentOptions.Center, false);
            UIFactory.Place(note.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(900f, 140f));
            _countdown = UIFactory.Text(_fullscreen, "", UITheme.FontBody, UITheme.Heading);
            UIFactory.Place(_countdown.rectTransform, new Vector2(0.5f, 0.38f), Vector2.zero, new Vector2(800f, 80f));
            _close = UIFactory.Button(_fullscreen, "CLOSE", UITheme.Grey, new Vector2(420f, 130f), Close, "close", UITheme.FontBody);
            UIFactory.Place(_close.Rect, new Vector2(0.5f, 0.25f), Vector2.zero, new Vector2(420f, 130f));
            _fullscreen.gameObject.SetActive(false);

            IsInitialized = true;
            onComplete?.Invoke(true);
        }

        public void LoadRewarded() { }
        public void LoadInterstitial() { }

        public void ShowRewarded(Action<AdResult> onFinished) => Show(true, onFinished);
        public void ShowInterstitial(Action<AdResult> onFinished) => Show(false, onFinished);

        private void Show(bool rewarded, Action<AdResult> onFinished)
        {
            if (!IsInitialized)
            {
                onFinished?.Invoke(AdResult.NotReady);
                return;
            }
            _pending = onFinished;
            _rewarded = rewarded;
            _completed = false;
            _fullscreen.gameObject.SetActive(true);
            _runner.StartCoroutine(Countdown(rewarded ? 3 : 2));
        }

        private IEnumerator Countdown(int seconds)
        {
            _close.SetText(_rewarded ? "SKIP" : "CLOSE");
            for (int s = seconds; s > 0; s--)
            {
                _countdown.text = _rewarded ? $"Reward in {s}s" : $"Closable in {s}s";
                _close.SetInteractable(_rewarded);
                yield return new WaitForSecondsRealtime(1f);
            }
            _completed = true;
            _countdown.text = _rewarded ? "Reward earned!" : "";
            _close.SetText("CLOSE");
            _close.SetInteractable(true);
        }

        private void Close()
        {
            if (_pending == null) return;
            _runner.StopAllCoroutines();
            _fullscreen.gameObject.SetActive(false);
            Action<AdResult> cb = _pending;
            _pending = null;
            cb(_completed ? AdResult.Completed : AdResult.Skipped);
        }

        public void ShowBanner()
        {
            if (_banner != null) _banner.gameObject.SetActive(true);
        }

        public void HideBanner()
        {
            if (_banner != null) _banner.gameObject.SetActive(false);
        }

        /// <summary>Hosts coroutines for the provider (plain C# classes can't run them).</summary>
        private sealed class AdRunner : MonoBehaviour { }
    }
}
