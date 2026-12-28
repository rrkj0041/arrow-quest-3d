using System.Collections.Generic;
using ArrowQuest.Gameplay;
using ArrowQuest.Progression;
using ArrowQuest.Snake;
using ArrowQuest.Visuals;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ArrowQuest.UI
{
    /// <summary>
    /// Sample: list of every level reached. A cleared level shows its object and stars and can be
    /// played again (progress stays where it was, rewards are paid again).
    /// </summary>
    public sealed class LevelsUI : UIScreen
    {
        private const int Cols = 4;
        private const float CellW = 210f, CellH = 250f, Gap = 10f;
        private RectTransform _page, _content;
        private ScrollRect _scroll;
        private TextMeshProUGUI _info;
        private static readonly Dictionary<int, string> _names = new Dictionary<int, string>();
        private static readonly Dictionary<string, Sprite> _sprites = new Dictionary<string, Sprite>();

        public override bool IsPopup => true;

        protected override void Build()
        {
            RectTransform panel = PopupFrame.Build(Root, "LEVELS", new Vector2(940f, 1500f), () => UI.ClosePopup(this), out _);
            PopTarget = panel;
            _info = UIFactory.Text(panel, "", 34f, UITheme.TextSoft, TextAlignmentOptions.Center, false);
            UIFactory.Place(_info.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -150f), new Vector2(820f, 50f));
            _page = UIFactory.Rect("Page", panel);
            UIFactory.Stretch(_page, 30, 30, 200, 40);
            _page.gameObject.AddComponent<RectMask2D>();
            Image hit = _page.gameObject.AddComponent<Image>();
            hit.color = new Color(0f, 0f, 0f, 0f);
            _content = UIFactory.Rect("Content", _page);
            _content.anchorMin = new Vector2(0f, 1f); _content.anchorMax = new Vector2(1f, 1f); _content.pivot = new Vector2(0.5f, 1f);
            _scroll = _page.gameObject.AddComponent<ScrollRect>();
            _scroll.content = _content;
            _scroll.viewport = _page;
            _scroll.horizontal = false;
            _scroll.movementType = ScrollRect.MovementType.Clamped;
            _scroll.scrollSensitivity = 40f;
        }

        internal static string ObjectName(int level)
        {
            if (_names.TryGetValue(level, out string n)) return n;
            LevelTag tag = LevelTags.Of(level);
            var cfg = SnakeConfig.For(level, tag);
            n = SnakeGenerator.MakeShape(level, cfg.N, tag == LevelTag.None ? 0.12 : 0.42).name;
            _names[level] = n;
            return n;
        }

        internal static Sprite SpriteFor(string slug)
        {
            if (slug == null) return null;
            if (_sprites.TryGetValue(slug, out Sprite s)) return s;
            Texture2D tex = Resources.Load<Texture2D>("ArrowQuest/obj_" + slug);
            if (tex != null) s = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
            _sprites[slug] = s;
            return s;
        }

        protected override void OnShow()
        {
            for (int i = _content.childCount - 1; i >= 0; i--) Destroy(_content.GetChild(i).gameObject);
            int highest = Mathf.Min(Game.Progress.HighestUnlockedLevel, LevelCatalog.TotalLevels);
            int current = Game.Progress.CurrentLevel;
            _info.text = $"{Game.Data.LevelStars.Count} cleared  •  tap a level to play it again";
            int rows = (highest + Cols - 1) / Cols;
            float rowH = CellH + Gap;
            _content.offsetMin = new Vector2(0f, -rows * rowH); _content.offsetMax = Vector2.zero;
            float totalW = Cols * CellW + (Cols - 1) * Gap;
            for (int lv = 1; lv <= highest; lv++)
            {
                int level = lv;
                int row = (lv - 1) / Cols, col = (lv - 1) % Cols;
                bool done = Game.Progress.IsCompleted(lv);
                Color tint = done ? UITheme.Blue : lv == current ? UITheme.Green : UITheme.Grey;
                UIButton b = UIFactory.Button(_content, "", tint, new Vector2(CellW, CellH), () => Game.ReplayLevel(level));
                RectTransform rt = b.Rect;
                rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 1f); rt.pivot = new Vector2(0.5f, 1f);
                rt.anchoredPosition = new Vector2(-totalW / 2f + CellW / 2f + col * (CellW + Gap), -row * rowH);
                var num = UIFactory.Text(rt, lv.ToString(), 40f, Color.white);
                UIFactory.Place(num.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -30f), new Vector2(CellW, 50f));
                if (done)
                {
                    string oname = ObjectName(lv);
                    Sprite sp = SpriteFor(PuzzleManager.SlugOf(oname));
                    if (sp == null)
                    {
                        var nm = UIFactory.Text(rt, oname, 30f, new Color(1f, 1f, 1f, 0.9f));
                        UIFactory.Place(nm.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, -4f), new Vector2(CellW - 20f, 80f));
                    }
                    else
                    if (sp != null)
                    {
                        Image icon = UIFactory.Image(rt, "Obj", sp, Color.white);
                        icon.preserveAspect = true;
                        UIFactory.Place(icon.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, -4f), new Vector2(CellW - 50f, CellH - 130f));
                    }
                    int stars = Game.Progress.GetStars(lv);
                    for (int s = 0; s < 3; s++)
                    {
                        Image st = UIFactory.Image(rt, "Star", TextureFactory.StarSprite, s < stars ? Color.white : new Color(1f, 1f, 1f, 0.25f));
                        UIFactory.Place(st.rectTransform, new Vector2(0.5f, 0f), new Vector2((s - 1) * 52f, 32f), new Vector2(50f, 50f));
                    }
                }
                else
                {
                    var play = UIFactory.Text(rt, lv == current ? "PLAY" : "", 36f, Color.white);
                    UIFactory.Place(play.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, -10f), new Vector2(CellW, 60f));
                }
            }
            float y = Mathf.Max(0f, (current - 1) / Cols * rowH - 300f);
            _content.anchoredPosition = new Vector2(0f, Mathf.Min(y, Mathf.Max(0f, rows * rowH - 1150f)));
        }
    }
}