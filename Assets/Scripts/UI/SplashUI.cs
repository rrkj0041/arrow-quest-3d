using ArrowQuest.Visuals;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ArrowQuest.UI
{
    /// <summary>Splash / loading screen at boot: animated logo, title and a progress bar.</summary>
    public sealed class SplashUI : UIScreen
    {
        private RectTransform _logo;
        private RectTransform _fill;
        private float _progress, _shown;

        protected override void Build()
        {
            UIFactory.Background(Root, UITheme.BgTop, UITheme.BgBottom);
            Image glow = UIFactory.Image(Root, "Glow", TextureFactory.Glow, new Color(0.6f, 0.85f, 1f, 0.45f));
            UIFactory.Place(glow.rectTransform, new Vector2(0.5f, 0.6f), Vector2.zero, new Vector2(1000f, 1000f));

            _logo = UIFactory.Image(Root, "Logo", TextureFactory.Logo, Color.white).rectTransform;
            UIFactory.Place(_logo, new Vector2(0.5f, 0.62f), Vector2.zero, new Vector2(520f, 520f));

            TitleBlock(Root, new Vector2(0.5f, 0.4f));

            RectTransform bar = UIFactory.Rect("Bar", Root);
            UIFactory.Place(bar, new Vector2(0.5f, 0.2f), Vector2.zero, new Vector2(640f, 44f));
            Image bg = UIFactory.Image(bar, "Bg", TextureFactory.RoundedRect, UITheme.PanelDark, true);
            UIFactory.Stretch(bg.rectTransform);
            Image fill = UIFactory.Image(bar, "Fill", TextureFactory.RoundedRect, UITheme.Yellow, true);
            _fill = fill.rectTransform;
            _fill.anchorMin = new Vector2(0f, 0f);
            _fill.anchorMax = new Vector2(0f, 1f);
            _fill.pivot = new Vector2(0f, 0.5f);
            _fill.offsetMin = new Vector2(6f, 6f);
            _fill.offsetMax = new Vector2(6f, -6f);

            TextMeshProUGUI note = UIFactory.Text(Root, "An original puzzle adventure", UITheme.FontSmall, UITheme.TextSoft, TextAlignmentOptions.Center, false);
            UIFactory.Place(note.rectTransform, new Vector2(0.5f, 0.14f), Vector2.zero, new Vector2(900f, 60f));
        }

        /// <summary>"ARROW QUEST" + "3D" badge, reused by the main menu.</summary>
        public static void TitleBlock(RectTransform parent, Vector2 anchor)
        {
            TextMeshProUGUI title = UIFactory.Heading(parent, "ARROW QUEST", 120f, Color.white);
            UIFactory.Place(title.rectTransform, anchor, new Vector2(0f, 30f), new Vector2(1000f, 150f));
            title.outlineWidth = 0.28f;
            title.gameObject.AddComponent<UIGradient>().Set(Color.white, new Color(0.7f, 0.9f, 1f));
            Image badge = UIFactory.Image(parent, "Badge3D", TextureFactory.RoundedRect, UITheme.Orange, true);
            UIFactory.Place(badge.rectTransform, anchor, new Vector2(0f, -78f), new Vector2(180f, 86f));
            badge.gameObject.AddComponent<UIGradient>().Set(UITheme.Yellow, UITheme.Orange);
            TextMeshProUGUI three = UIFactory.Text(badge.rectTransform, "3D", 64f, Color.white);
            three.outlineWidth = 0.2f;
            three.outlineColor = new Color(0.6f, 0.25f, 0f);
            UIFactory.Stretch(three.rectTransform, 4, 4, 2, 6);
        }

        public void SetProgress(float p) => _progress = Mathf.Clamp01(p);

        protected override void Update()
        {
            base.Update();
            _shown = Mathf.MoveTowards(_shown, _progress, Time.unscaledDeltaTime * 1.5f);
            if (_fill != null) _fill.sizeDelta = new Vector2(Mathf.Max(30f, 628f * _shown), _fill.sizeDelta.y);
            if (_logo != null)
            {
                float s = 1f + Mathf.Sin(Time.unscaledTime * 2.2f) * 0.03f;
                _logo.localScale = new Vector3(s, s, 1f);
                _logo.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(Time.unscaledTime * 1.3f) * 3f);
            }
        }
    }
}
