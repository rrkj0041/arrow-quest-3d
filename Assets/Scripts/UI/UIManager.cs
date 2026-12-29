using System.Collections;
using System.Collections.Generic;
using ArrowQuest.Core;
using ArrowQuest.Visuals;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ArrowQuest.UI
{
    /// <summary>
    /// Creates the canvas, all screens and popups, and handles navigation, toasts,
    /// screen transitions and the Android back button.
    /// </summary>
    public sealed class UIManager : MonoBehaviour
    {
        private readonly List<UIScreen> _screens = new List<UIScreen>();
        private readonly Stack<UIScreen> _popups = new Stack<UIScreen>();
        private GameManager _game;
        private RectTransform _safeRoot;
        private RectTransform _overlayRoot;
        private CanvasGroup _fader;
        private RectTransform _toast;
        private TextMeshProUGUI _toastText;
        private Coroutine _toastRoutine;
        private RectTransform _spinner;

        public Canvas Canvas { get; private set; }
        public RectTransform SafeRoot => _safeRoot;
        public RectTransform OverlayRoot => _overlayRoot;
        public UIScreen CurrentScreen { get; private set; }

        public SplashUI Splash { get; private set; }
        public MainMenuUI MainMenu { get; private set; }
        public WorldMapUI WorldSelect { get; private set; }
        public LevelSelectionUI LevelSelect { get; private set; }
        public GameplayUI Gameplay { get; private set; }
        public PauseUI Pause { get; private set; }
        public VictoryUI Victory { get; private set; }
        public RetryUI Retry { get; private set; }
        public ShopUI Shop { get; private set; }
        public SettingsUI Settings { get; private set; }
        public DailyRewardUI DailyReward { get; private set; }
        public AchievementsUI Achievements { get; private set; }
        public LevelsUI Levels { get; private set; }
        public PathUI PathScreen { get; private set; }
        public TimeAttackPathUI TimeAttackPath { get; private set; }
        public AreaUnlockedUI AreaUnlocked { get; private set; }
        public TutorialOverlay Tutorial { get; private set; }
        public LevelIntroUI LevelIntro { get; private set; }
        public TimeAttackResultUI TimeAttackResult { get; private set; }
        public WeeklyEventUI WeeklyEvent { get; private set; }

        public void Build(GameManager game)
        {
            _game = game;

            var canvasGo = new GameObject("UI Canvas", typeof(RectTransform));
            canvasGo.layer = 5;
            canvasGo.transform.SetParent(transform, false);
            Canvas = canvasGo.AddComponent<Canvas>();
            Canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            Canvas.sortingOrder = 10;
            Canvas.pixelPerfect = false;
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = UITheme.ReferenceResolution;
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            canvasGo.AddComponent<ResponsiveCanvasScaler>();
            canvasGo.AddComponent<GraphicRaycaster>();

            if (FindEventSystem() == null)
            {
                var es = new GameObject("EventSystem");
                es.transform.SetParent(transform, false);
                es.AddComponent<EventSystem>();
                es.AddComponent<StandaloneInputModule>();
            }

            _safeRoot = UIFactory.Rect("SafeArea", canvasGo.transform);
            _safeRoot.gameObject.AddComponent<SafeAreaFitter>();

            Splash = AddScreen<SplashUI>("Splash");
            MainMenu = AddScreen<MainMenuUI>("MainMenu");
            WorldSelect = AddScreen<WorldMapUI>("WorldSelect");
            LevelSelect = AddScreen<LevelSelectionUI>("LevelSelect");
            Gameplay = AddScreen<GameplayUI>("Gameplay");
            Tutorial = AddScreen<TutorialOverlay>("Tutorial");
            Pause = AddScreen<PauseUI>("Pause");
            Victory = AddScreen<VictoryUI>("Victory");
            Retry = AddScreen<RetryUI>("Retry");
            Shop = AddScreen<ShopUI>("Shop");
            Settings = AddScreen<SettingsUI>("Settings");
            DailyReward = AddScreen<DailyRewardUI>("DailyReward");
            Achievements = AddScreen<AchievementsUI>("Achievements");
            Levels = AddScreen<LevelsUI>("Levels");
            PathScreen = AddScreen<PathUI>("Path");
            TimeAttackPath = AddScreen<TimeAttackPathUI>("TimeAttackPath");
            AreaUnlocked = AddScreen<AreaUnlockedUI>("AreaUnlocked");
            TimeAttackResult = AddScreen<TimeAttackResultUI>("TimeAttackResult");
            WeeklyEvent = AddScreen<WeeklyEventUI>("WeeklyEvent");
            LevelIntro = AddScreen<LevelIntroUI>("LevelIntro");

            // Overlay layer for flying coins, toasts and fades (always on top, full screen).
            _overlayRoot = UIFactory.Rect("Overlay", canvasGo.transform);
            UIFactory.Stretch(_overlayRoot);
            BuildToast();
            BuildFader();

        }

        private static EventSystem FindEventSystem() => EventSystem.current;

        private T AddScreen<T>(string name) where T : UIScreen
        {
            RectTransform rt = UIFactory.Rect(name, _safeRoot);
            rt.gameObject.AddComponent<CanvasGroup>();
            T screen = rt.gameObject.AddComponent<T>();
            screen.Setup(_game, this);
            _screens.Add(screen);
            return screen;
        }

        // ---------------------------------------------------------------- Navigation
        /// <summary>Switches the main (full) screen and closes any popups.</summary>
        public void ShowScreen(UIScreen screen)
        {
            CloseAllPopups();
            foreach (UIScreen s in _screens)
                if (s != screen && !s.IsPopup && s.IsVisible) s.Hide();
            CurrentScreen = screen;
            screen.Show();
        }

        public void OpenPopup(UIScreen popup)
        {
            if (popup.IsVisible) return;
            _popups.Push(popup);
            popup.Show();
        }

        public void ClosePopup(UIScreen popup)
        {
            if (!popup.IsVisible) return;
            popup.Hide();
            // Rebuild the stack without this popup.
            var keep = new List<UIScreen>(_popups);
            keep.Remove(popup);
            _popups.Clear();
            for (int i = keep.Count - 1; i >= 0; i--) _popups.Push(keep[i]);
        }

        public void CloseAllPopups()
        {
            while (_popups.Count > 0)
            {
                UIScreen p = _popups.Pop();
                if (p.IsVisible) p.Hide();
            }
        }

        public bool AnyPopupOpen => _popups.Count > 0;

        /// <summary>Android back button. Returns true if the UI consumed it.</summary>
        public bool HandleBack()
        {
            if (_popups.Count > 0)
            {
                UIScreen top = _popups.Peek();
                if (top.OnBack()) return true;
                ClosePopup(top);
                return true;
            }
            return CurrentScreen != null && CurrentScreen.OnBack();
        }

        // ---------------------------------------------------------------- Toast
        private void BuildToast()
        {
            _toast = UIFactory.Rect("Toast", _overlayRoot);
            UIFactory.Place(_toast, new Vector2(0.5f, 0.5f), new Vector2(0f, -120f), new Vector2(860f, 120f));
            Image bg = UIFactory.Image(_toast, "Bg", TextureFactory.RoundedRect, new Color(0.1f, 0.06f, 0.25f, 0.92f), true);
            UIFactory.Stretch(bg.rectTransform);
            _toastText = UIFactory.Text(_toast, "", UITheme.FontBody, Color.white);
            UIFactory.Stretch(_toastText.rectTransform, 30, 30, 10, 10);
            _toast.gameObject.AddComponent<CanvasGroup>().alpha = 0f;
            _toast.gameObject.SetActive(false);
        }

        public void Toast(string message, float seconds = 1.6f)
        {
            if (_toastRoutine != null) StopCoroutine(_toastRoutine);
            _toastRoutine = StartCoroutine(ToastRoutine(message, seconds));
        }

        private IEnumerator ToastRoutine(string message, float seconds)
        {
            _toast.gameObject.SetActive(true);
            _toast.SetAsLastSibling();
            _toastText.text = message;
            var cg = _toast.GetComponent<CanvasGroup>();
            cg.blocksRaycasts = false;
            yield return Tween.Run(0.18f, Ease.OutBack, k =>
            {
                cg.alpha = Mathf.Clamp01(k);
                _toast.localScale = Vector3.one * Mathf.Lerp(0.8f, 1f, k);
            });
            yield return Tween.Delay(seconds, null);
            yield return Tween.Fade(cg, 1f, 0f, 0.25f);
            _toast.gameObject.SetActive(false);
            _toastRoutine = null;
        }

        // ---------------------------------------------------------------- Transitions
        private void BuildFader()
        {
            Image img = UIFactory.Image(_overlayRoot, "Loading", null, Color.white);
            UIFactory.Stretch(img.rectTransform);
            img.gameObject.AddComponent<UIGradient>().Set(UITheme.BgTop, UITheme.BgBottom);
            // Loading screen content: spinning snowflake + label.
            _spinner = UIFactory.Image(img.rectTransform, "Spinner", TextureFactory.Icon("snowflake"), Color.white).rectTransform;
            UIFactory.Place(_spinner, new Vector2(0.5f, 0.5f), new Vector2(0f, 40f), new Vector2(160f, 160f));
            TextMeshProUGUI loading = UIFactory.Text(img.rectTransform, "LOADING...", UITheme.FontBody, Color.white);
            UIFactory.Place(loading.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, -100f), new Vector2(600f, 80f));
            _fader = img.gameObject.AddComponent<CanvasGroup>();
            _fader.alpha = 0f;
            _fader.blocksRaycasts = false;
            img.gameObject.SetActive(false);
        }

        /// <summary>Fades to dark, runs <paramref name="midpoint"/>, fades back (smooth screen transition).</summary>
        public void Transition(System.Action midpoint)
        {
            StartCoroutine(TransitionRoutine(midpoint));
        }

        private IEnumerator TransitionRoutine(System.Action midpoint)
        {
            _fader.gameObject.SetActive(true);
            _fader.transform.SetAsLastSibling();
            _fader.blocksRaycasts = true;
            yield return Tween.Fade(_fader, 0f, 1f, 0.2f);
            midpoint?.Invoke();
            yield return null;
            yield return null;
            yield return Tween.Fade(_fader, 1f, 0f, 0.3f);
            _fader.blocksRaycasts = false;
            _fader.gameObject.SetActive(false);
        }

        public bool IsTransitioning => _fader != null && _fader.gameObject.activeSelf;

        private void Update()
        {
            if (Tutorial != null) Tutorial.SetSuppressed(AnyPopupOpen || CurrentScreen == Retry);
            if (_spinner != null && _fader.gameObject.activeSelf) _spinner.Rotate(0f, 0f, -180f * Time.unscaledDeltaTime);
        }

        // ---------------------------------------------------------------- Coin fly
        /// <summary>Spawns coins that fly from a screen point to the target counter.</summary>
        public void FlyCoins(Vector2 fromScreen, CoinCounter target, int count, System.Action onEachArrive, System.Action onDone)
        {
            StartCoroutine(FlyCoinsRoutine(fromScreen, target, count, onEachArrive, onDone));
        }

        private IEnumerator FlyCoinsRoutine(Vector2 fromScreen, CoinCounter target, int count, System.Action onEach, System.Action onDone)
        {
            count = Mathf.Clamp(count, 1, 12);
            int arrived = 0;
            Camera uiCam = null;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(_overlayRoot, fromScreen, uiCam, out Vector2 from);
            Vector2 toScreen = RectTransformUtility.WorldToScreenPoint(uiCam, target.CoinIcon != null ? target.CoinIcon.position : target.transform.position);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(_overlayRoot, toScreen, uiCam, out Vector2 to);
            for (int i = 0; i < count; i++)
            {
                Image coin = UIFactory.Image(_overlayRoot, "FlyCoin", TextureFactory.CoinSprite, Color.white);
                coin.rectTransform.sizeDelta = new Vector2(90f, 90f);
                Vector2 scatter = Random.insideUnitCircle * 140f;
                Vector2 mid = from + scatter;
                StartCoroutine(FlyOne(coin.rectTransform, from, mid, to, () =>
                {
                    arrived++;
                    target.Pulse();
                    onEach?.Invoke();
                }));
                yield return new WaitForSecondsRealtime(0.05f);
            }
            while (arrived < count) yield return null;
            onDone?.Invoke();
        }

        private IEnumerator FlyOne(RectTransform coin, Vector2 from, Vector2 mid, Vector2 to, System.Action arrived)
        {
            yield return Tween.Run(0.18f, Ease.OutCubic, k => coin.anchoredPosition = Vector2.Lerp(from, mid, k));
            yield return Tween.Run(0.45f, Ease.InOutQuad, k =>
            {
                Vector2 p = Vector2.Lerp(mid, to, k);
                p.y += Mathf.Sin(k * Mathf.PI) * 120f;
                coin.anchoredPosition = p;
                coin.localScale = Vector3.one * Mathf.Lerp(1f, 0.6f, k);
            });
            arrived?.Invoke();
            Destroy(coin.gameObject);
        }
    }
}
