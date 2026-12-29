using System;
using ArrowQuest.Audio;
using ArrowQuest.Visuals;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ArrowQuest.UI
{
    /// <summary>Handle to a styled button built by <see cref="UIFactory"/>.</summary>
    public sealed class UIButton : MonoBehaviour
    {
        public Button Button;
        public Image Background;
        public TextMeshProUGUI Label;
        public Image Icon;
        public RectTransform Rect;
        public TextMeshProUGUI Badge;
        public GameObject BadgeRoot;

        public void SetText(string text)
        {
            if (Label != null) Label.text = text;
        }

        public void SetInteractable(bool interactable)
        {
            Button.interactable = interactable;
            if (Background != null) Background.color = new Color(Background.color.r, Background.color.g, Background.color.b, interactable ? 1f : 0.45f);
        }

        public void SetBadge(string text)
        {
            if (BadgeRoot == null) return;
            BadgeRoot.SetActive(!string.IsNullOrEmpty(text));
            if (Badge != null) Badge.text = text;
        }
    }

    /// <summary>Squash-on-press animation + click sound for every button.</summary>
    public sealed class UIButtonFx : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        public static AudioManager Audio;
        private Vector3 _baseScale = Vector3.one;
        private bool _pressed;
        private float _k = 1f, _vel;
        private Button _button;

        private void Awake()
        {
            _baseScale = transform.localScale;
            _button = GetComponent<Button>();
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (_button != null && !_button.interactable) return;
            _pressed = true;
            Audio?.Play(Sfx.Click);
            Gameplay.Haptics.Light();
        }

        public void OnPointerUp(PointerEventData eventData) => _pressed = false;
        public void OnPointerExit(PointerEventData eventData) => _pressed = false;

        private void Update()
        {
            // Spring: squashes on press, overshoots a little on release.
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.04f);
            float target = _pressed ? 0.90f : 1f;
            _vel += (target - _k) * 520f * dt;
            _vel *= Mathf.Exp(-15f * dt);
            _k += _vel * dt;
            transform.localScale = _baseScale * _k;
        }

        private void OnDisable()
        {
            _pressed = false;
            _k = 1f; _vel = 0f;
            transform.localScale = _baseScale;
        }
    }

    /// <summary>
    /// Builds the whole UI from code with consistent styling (rounded glossy buttons,
    /// gradients, outlined headings). Avoids hand-authored prefabs so the project opens
    /// and runs straight from source.
    /// </summary>
    public static class UIFactory
    {
        private static TMP_FontAsset _font;
        private static bool _fontResolved;

        /// <summary>
        /// The TextMeshPro default font (from TMP Essential Resources). If those haven't been
        /// imported yet, a dynamic SDF font is created from Unity's built-in font so text still shows.
        /// </summary>
        public static TMP_FontAsset Font
        {
            get
            {
                if (_fontResolved) return _font;
                _fontResolved = true;
                try
                {
                    _font = TMP_Settings.defaultFontAsset;
                }
                catch (Exception)
                {
                    _font = null;
                }
                if (_font == null) _font = Resources.Load<TMP_FontAsset>("Fonts & Materials/LiberationSans SDF");
                if (_font == null)
                {
                    Font builtin = null;
                    try { builtin = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); } catch (Exception) { }
                    if (builtin == null)
                    {
                        try { builtin = Resources.GetBuiltinResource<Font>("Arial.ttf"); } catch (Exception) { }
                    }
                    if (builtin != null) _font = TMP_FontAsset.CreateFontAsset(builtin);
                    if (_font == null) Debug.LogError("[ArrowQuest] No TextMeshPro font available. Import TMP Essential Resources (Window > TextMeshPro).");
                }
                if (_font != null)
                {
                    try
                    {
                        Font ttf = Resources.Load<Font>("Fonts/LilitaOne-Regular");
                        if (ttf != null)
                        {
                            TMP_FontAsset round = TMP_FontAsset.CreateFontAsset(ttf, 90, 9, UnityEngine.TextCore.LowLevel.GlyphRenderMode.SDFAA, 1024, 1024, AtlasPopulationMode.Dynamic, true);
                            if (round != null)
                            {
                                round.fallbackFontAssetTable = new System.Collections.Generic.List<TMP_FontAsset> { _font };
                                _font = round;
                            }
                        }
                    }
                    catch (Exception e) { Debug.LogWarning("[ArrowQuest] Rounded font unavailable: " + e.Message); }
                }
                return _font;
            }
        }

        // ---------------------------------------------------------------- Rect helpers
        public static RectTransform Rect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = 5; // UI
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            return rt;
        }

        public static RectTransform Stretch(RectTransform rt, float left = 0f, float right = 0f, float top = 0f, float bottom = 0f)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.offsetMin = new Vector2(left, bottom);
            rt.offsetMax = new Vector2(-right, -top);
            return rt;
        }

        /// <summary>Anchors at a normalized point of the parent with a fixed size.</summary>
        public static RectTransform Place(RectTransform rt, Vector2 anchor, Vector2 position, Vector2 size, Vector2? pivot = null)
        {
            rt.anchorMin = anchor;
            rt.anchorMax = anchor;
            rt.pivot = pivot ?? new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = position;
            rt.sizeDelta = size;
            return rt;
        }

        // ---------------------------------------------------------------- Graphics
        public static Image Image(Transform parent, string name, Sprite sprite, Color color, bool sliced = false)
        {
            RectTransform rt = Rect(name, parent);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = sprite;
            img.color = color;
            img.raycastTarget = false;
            if (sliced)
            {
                img.type = UnityEngine.UI.Image.Type.Sliced;
                img.pixelsPerUnitMultiplier = 1f;
            }
            return img;
        }

        public static TextMeshProUGUI Text(Transform parent, string text, float size, Color color,
            TextAlignmentOptions align = TextAlignmentOptions.Center, bool bold = true, string name = "Text")
        {
            RectTransform rt = Rect(name, parent);
            var t = rt.gameObject.AddComponent<TextMeshProUGUI>();
            if (Font != null) t.font = Font;
            t.text = text;
            t.fontSize = size;
            t.color = color;
            t.alignment = align;
            t.fontStyle = bold ? FontStyles.Bold : FontStyles.Normal;
            t.raycastTarget = false;
            t.enableAutoSizing = true;
            t.fontSizeMin = size * 0.5f;
            t.fontSizeMax = size;
            return t;
        }

        /// <summary>Big outlined heading (e.g. "LEVEL CLEARED!").</summary>
        public static TextMeshProUGUI Heading(Transform parent, string text, float size, Color color)
        {
            TextMeshProUGUI t = Text(parent, text, size, color, TextAlignmentOptions.Center, true, "Heading");
            t.outlineWidth = 0.22f;
            t.outlineColor = UITheme.Outline;
            t.characterSpacing = 2f;
            return t;
        }

        /// <summary>Full-screen gradient background.</summary>
        public static Image Background(Transform parent, Color top, Color bottom)
        {
            Image bg = Image(parent, "Background", null, Color.white);
            Stretch(bg.rectTransform);
            bg.gameObject.AddComponent<UIGradient>().Set(top, bottom);
            bg.raycastTarget = true; // blocks clicks to the board behind full screens
            return bg;
        }

        /// <summary>Sample look: turns a flat dark HUD plate into a glossy purple plate with a light border and a shine band.</summary>
        public static void Gloss(Image bg)
        {
            if (!Visuals.SampleLook.Enabled || bg == null) return;
            Transform parent = bg.transform.parent;
            bool simple = Visuals.SampleLook.Simple;
            Image border = Image(parent, bg.name + "Border", TextureFactory.RoundedRect, simple ? new Color(1f, 1f, 1f, 0.95f) : new Color(0.62f, 0.92f, 1f, 0.95f), true);
            border.transform.SetSiblingIndex(bg.transform.GetSiblingIndex());
            RectTransform br = border.rectTransform, r = bg.rectTransform;
            br.anchorMin = r.anchorMin; br.anchorMax = r.anchorMax; br.pivot = r.pivot;
            br.anchoredPosition = r.anchoredPosition; br.sizeDelta = r.sizeDelta + new Vector2(8f, 8f);
            if (r.anchorMin != r.anchorMax) { br.offsetMin = r.offsetMin - new Vector2(4f, 4f); br.offsetMax = r.offsetMax + new Vector2(4f, 4f); }
            bg.color = Color.white;
            if (simple) { var sg = bg.GetComponent<UIGradient>() ?? bg.gameObject.AddComponent<UIGradient>(); sg.Set(new Color(0.47f, 0.78f, 1f), new Color(0.16f, 0.43f, 0.9f)); }
            else if (bg.GetComponent<UIGradient>() == null) bg.gameObject.AddComponent<UIGradient>().Set(new Color(0.40f, 0.30f, 0.86f), new Color(0.13f, 0.09f, 0.45f));
            Image shine = Image(bg.transform, "Shine", TextureFactory.RoundedRect, new Color(1f, 1f, 1f, 0.20f), true);
            RectTransform sr = shine.rectTransform;
            sr.anchorMin = new Vector2(0f, 0.5f); sr.anchorMax = new Vector2(1f, 1f);
            sr.offsetMin = new Vector2(8f, 0f); sr.offsetMax = new Vector2(-8f, -5f);
        }

        /// <summary>Sample look: white glass edge around a button.</summary>
        private static void AddGlassEdge(RectTransform rt)
        {
            if (!Visuals.SampleLook.Simple) return;
            var o = rt.gameObject.AddComponent<UnityEngine.UI.Outline>();
            o.effectColor = new Color(1f, 1f, 1f, 0.9f);
            o.effectDistance = new Vector2(3f, -3f);
        }

        /// <summary>Rounded glossy card with border, like the reference victory panel.</summary>
        public static RectTransform Panel(Transform parent, Vector2 size, Color top, Color bottom, string name = "Panel")
        {
            RectTransform root = Rect(name, parent);
            root.sizeDelta = size;
            Image border = Image(root, "Border", TextureFactory.RoundedRect, UITheme.PanelBorder, true);
            Stretch(border.rectTransform, -10, -10, -10, -10);
            border.gameObject.AddComponent<UIGradient>().Set(Color.white, Visuals.SampleLook.Simple ? Color.white : new Color(0.75f, 0.72f, 0.95f));
            Image body = Image(root, "Body", TextureFactory.RoundedRect, Color.white, true);
            Stretch(body.rectTransform);
            body.gameObject.AddComponent<UIGradient>().Set(top, bottom);
            body.raycastTarget = true;
            Image shine = Image(root, "Shine", TextureFactory.RoundedRect, new Color(1f, 1f, 1f, 0.12f), true);
            Stretch(shine.rectTransform, 18, 18, 14, size.y * 0.55f);
            return root;
        }

        // ---------------------------------------------------------------- Buttons
        public static UIButton Button(Transform parent, string label, Color color, Vector2 size, Action onClick,
            string icon = null, float fontSize = UITheme.FontLarge)
        {
            RectTransform rt = Rect("Button_" + label, parent);
            rt.sizeDelta = size;
            var bg = rt.gameObject.AddComponent<Image>();
            bg.sprite = TextureFactory.ButtonShape;
            bg.type = UnityEngine.UI.Image.Type.Sliced;
            bg.color = Color.white;
            rt.gameObject.AddComponent<UIGradient>().Set(UITheme.Lighten(color, 0.25f), UITheme.Darken(color, 0.82f));
            var button = rt.gameObject.AddComponent<Button>();
            button.targetGraphic = bg;
            ColorBlock cb = button.colors;
            cb.pressedColor = new Color(0.85f, 0.85f, 0.85f);
            cb.disabledColor = new Color(0.6f, 0.6f, 0.6f, 0.6f);
            button.colors = cb;
            if (onClick != null) button.onClick.AddListener(() => onClick());
            rt.gameObject.AddComponent<UIButtonFx>();
            AddGlassEdge(rt);

            var handle = rt.gameObject.AddComponent<UIButton>();
            handle.Button = button;
            handle.Background = bg;
            handle.Rect = rt;

            float iconSize = Mathf.Min(size.y * 0.5f, 90f);
            bool hasLabel = !string.IsNullOrEmpty(label);
            if (!string.IsNullOrEmpty(icon))
            {
                handle.Icon = Image(rt, "Icon", TextureFactory.Icon(icon), Color.white);
                Place(handle.Icon.rectTransform, new Vector2(hasLabel ? 0f : 0.5f, 0.55f),
                    hasLabel ? new Vector2(iconSize * 0.5f + 36f, 0f) : Vector2.zero, new Vector2(iconSize, iconSize));
            }
            if (hasLabel)
            {
                handle.Label = Text(rt, label, fontSize, Color.white);
                handle.Label.outlineWidth = 0.18f;
                handle.Label.outlineColor = UITheme.Darken(color, 0.45f);
                Stretch(handle.Label.rectTransform, string.IsNullOrEmpty(icon) ? 24f : iconSize + 48f, 24f, 8f, 18f);
            }
            return handle;
        }

        /// <summary>Round icon button with an optional caption underneath.</summary>
        public static UIButton RoundButton(Transform parent, string icon, Color color, float diameter, Action onClick, string caption = null)
        {
            RectTransform rt = Rect("Round_" + icon, parent);
            rt.sizeDelta = new Vector2(diameter, diameter);
            var bg = rt.gameObject.AddComponent<Image>();
            bg.sprite = TextureFactory.CircleButton;
            bg.color = Color.white;
            rt.gameObject.AddComponent<UIGradient>().Set(UITheme.Lighten(color, 0.25f), UITheme.Darken(color, 0.8f));
            var button = rt.gameObject.AddComponent<Button>();
            button.targetGraphic = bg;
            if (onClick != null) button.onClick.AddListener(() => onClick());
            rt.gameObject.AddComponent<UIButtonFx>();
            AddGlassEdge(rt);

            var handle = rt.gameObject.AddComponent<UIButton>();
            handle.Button = button;
            handle.Background = bg;
            handle.Rect = rt;
            handle.Icon = Image(rt, "Icon", TextureFactory.Icon(icon), Color.white);
            Place(handle.Icon.rectTransform, new Vector2(0.5f, 0.55f), Vector2.zero, new Vector2(diameter * 0.5f, diameter * 0.5f));

            if (!string.IsNullOrEmpty(caption))
            {
                handle.Label = Text(rt, caption, UITheme.FontSmall, Color.white);
                handle.Label.outlineWidth = 0.2f;
                handle.Label.outlineColor = UITheme.Outline;
                Place(handle.Label.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, -34f), new Vector2(diameter * 1.6f, 50f));
            }

            // Small badge (e.g. hint price) at the top-right.
            Image badgeBg = Image(rt, "Badge", TextureFactory.RoundedRect, UITheme.Red, true);
            Place(badgeBg.rectTransform, new Vector2(1f, 1f), new Vector2(-12f, -12f), new Vector2(92f, 54f));
            handle.BadgeRoot = badgeBg.gameObject;
            handle.Badge = Text(badgeBg.rectTransform, "", 32f, Color.white);
            Stretch(handle.Badge.rectTransform, 6, 6, 2, 4);
            badgeBg.gameObject.SetActive(false);
            return handle;
        }

        /// <summary>Coin counter pill: coin icon + number.</summary>
        public static CoinCounter CoinPill(Transform parent, Vector2 anchor, Vector2 position)
        {
            RectTransform rt = Rect("CoinPill", parent);
            Place(rt, anchor, position, new Vector2(300f, 96f), anchor);
            Image bg = Image(rt, "Bg", TextureFactory.RoundedRect, UITheme.PanelDark, true);
            Stretch(bg.rectTransform);
            Gloss(bg);
            Image coin = Image(rt, "Coin", TextureFactory.CoinSprite, Color.white);
            Place(coin.rectTransform, new Vector2(0f, 0.5f), new Vector2(46f, 0f), new Vector2(104f, 104f));
            TextMeshProUGUI label = Text(rt, "0", UITheme.FontBody, UITheme.PlateText, TextAlignmentOptions.Right);
            Stretch(label.rectTransform, 100f, 30f, 6f, 6f);
            var counter = rt.gameObject.AddComponent<CoinCounter>();
            counter.Label = label;
            counter.CoinIcon = coin.rectTransform;
            return counter;
        }

        /// <summary>Row of three stars; returns the star images (filled sprites toggled later).</summary>
        public static Image[] Stars(Transform parent, float size, float spacing, float middleLift = 0f)
        {
            var stars = new Image[3];
            for (int i = 0; i < 3; i++)
            {
                Image s = Image(parent, "Star" + i, TextureFactory.StarEmptySprite, Color.white);
                float x = (i - 1) * (size + spacing);
                float y = i == 1 ? middleLift : 0f;
                float scale = i == 1 ? 1.15f : 1f;
                Place(s.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(x, y), Vector2.one * size * scale);
                stars[i] = s;
            }
            return stars;
        }

        /// <summary>On/off switch row used in Settings.</summary>
        public static UISwitch Switch(Transform parent, string icon, string label, bool initial, Action<bool> onChanged)
        {
            RectTransform row = Rect("Switch_" + label, parent);
            row.sizeDelta = new Vector2(760f, 120f);
            Image iconImg = Image(row, "Icon", TextureFactory.Icon(icon), Color.white);
            Place(iconImg.rectTransform, new Vector2(0f, 0.5f), new Vector2(50f, 0f), new Vector2(76f, 76f));
            TextMeshProUGUI text = Text(row, label, UITheme.FontBody, Color.white, TextAlignmentOptions.Left);
            Place(text.rectTransform, new Vector2(0f, 0.5f), new Vector2(110f, 0f), new Vector2(420f, 90f), new Vector2(0f, 0.5f));

            RectTransform track = Rect("Track", row);
            Place(track, new Vector2(1f, 0.5f), new Vector2(-100f, 0f), new Vector2(180f, 88f));
            var trackImg = track.gameObject.AddComponent<Image>();
            trackImg.sprite = TextureFactory.RoundedRect;
            trackImg.type = UnityEngine.UI.Image.Type.Sliced;
            var button = track.gameObject.AddComponent<Button>();
            button.targetGraphic = trackImg;
            track.gameObject.AddComponent<UIButtonFx>();
            Image knob = Image(track, "Knob", TextureFactory.Circle, Color.white);
            Place(knob.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(72f, 72f));

            var sw = row.gameObject.AddComponent<UISwitch>();
            sw.Init(trackImg, knob.rectTransform, text, initial, onChanged);
            button.onClick.AddListener(sw.Toggle);
            return sw;
        }
    }

    /// <summary>Animated on/off toggle.</summary>
    public sealed class UISwitch : MonoBehaviour
    {
        private Image _track;
        private RectTransform _knob;
        private Action<bool> _onChanged;
        public TextMeshProUGUI Label { get; private set; }
        public bool Value { get; private set; }

        public void Init(Image track, RectTransform knob, TextMeshProUGUI label, bool value, Action<bool> onChanged)
        {
            _track = track;
            _knob = knob;
            Label = label;
            _onChanged = onChanged;
            Set(value, false);
        }

        public void Toggle()
        {
            Set(!Value, true);
            _onChanged?.Invoke(Value);
        }

        public void Set(bool value, bool animate)
        {
            Value = value;
            _track.color = value ? UITheme.Green : UITheme.Grey;
            Vector2 target = new Vector2(value ? 46f : -46f, 0f);
            if (!animate || !isActiveAndEnabled)
            {
                _knob.anchoredPosition = target;
                return;
            }
            Vector2 from = _knob.anchoredPosition;
            StartCoroutine(Tween.Run(0.15f, Ease.OutCubic, k => _knob.anchoredPosition = Vector2.Lerp(from, target, k)));
        }
    }
}
