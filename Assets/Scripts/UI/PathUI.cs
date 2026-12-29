using System.Collections.Generic;
using ArrowQuest.Economy;
using ArrowQuest.Visuals;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ArrowQuest.UI
{
    /// <summary>
    /// Sample home screen: a smooth winding path of levels that opens at the current level.
    /// Cleared levels show their object and stars, the current one a "?" and a big PLAY button,
    /// a free gift sits after every 20th level. Only the part near the screen is drawn, and
    /// the path never shows how many levels the game has (it just fades out above the next few).
    /// </summary>
    public sealed class PathUI : UIScreen
    {
        private const float Gap = 190f, Amp = 240f, Wave = 1300f, Base = 250f;
        private const int Ahead = 8, GiftEvery = 20, GiftCoins = 150;

        private RectTransform _page, _content;
        private ScrollRect _scroll;
        private CoinCounter _coins;
        private TextMeshProUGUI _stars, _title, _playLabel;
        private UIButton _reward;
        private readonly Dictionary<int, RectTransform> _nodes = new Dictionary<int, RectTransform>();
        private readonly List<Image> _band = new List<Image>(), _dots = new List<Image>();
        private int _highest, _current, _maxIdx, _pathIdx;
        private float _lastOffset = -9999f;

        // ---- geometry: stop index 1.. along the path; levels and gifts interleaved.
        private static int IndexOfLevel(int level) => level + (level - 1) / GiftEvery;
        private const float GiftRoom = 70f;
        private static float YOf(int idx) => Base + idx * Gap + GiftRoom * (IsGift(idx) ? 2 * (idx / (GiftEvery + 1)) - 1 : 2 * (idx / (GiftEvery + 1)));
        private static float XOf(float y) => 540f + Amp * Mathf.Sin(y / Wave * 2f * Mathf.PI);
        private static bool IsGift(int idx) => idx % (GiftEvery + 1) == 0;
        private static int LevelOfIndex(int idx) => idx - idx / (GiftEvery + 1);

        protected override void Build()
        {
            _page = UIFactory.Rect("Page", Root);
            UIFactory.Stretch(_page);
            _page.offsetMax = new Vector2(0f, -270f); // nothing scrolls up under the title and pills
            _page.gameObject.AddComponent<RectMask2D>();
            Image hit = _page.gameObject.AddComponent<Image>();
            hit.color = new Color(0f, 0f, 0f, 0f);
            _content = UIFactory.Rect("Content", _page);
            _content.anchorMin = new Vector2(0f, 0f); _content.anchorMax = new Vector2(1f, 0f); _content.pivot = new Vector2(0.5f, 0f);
            _content.gameObject.AddComponent<Canvas>(); // scrolling only moves this canvas; the HUD is not rebuilt every frame
            _content.gameObject.AddComponent<GraphicRaycaster>();
            _scroll = _page.gameObject.AddComponent<ScrollRect>();
            _scroll.content = _content;
            _scroll.viewport = _page;
            _scroll.horizontal = false;
            _scroll.movementType = ScrollRect.MovementType.Elastic;
            _scroll.elasticity = 0.1f;
            _scroll.scrollSensitivity = 60f;
            _scroll.inertia = true;
            _scroll.decelerationRate = 0.22f;

            // Soft shades under the buttons and the top bar.
            Image top = UIFactory.Image(Root, "TopShade", null, Color.white);
            UIFactory.Place(top.rectTransform, new Vector2(0.5f, 1f), Vector2.zero, new Vector2(1200f, 330f), new Vector2(0.5f, 1f));
            top.gameObject.AddComponent<UIGradient>().Set(new Color(0.03f, 0.1f, 0.35f, 0.85f), new Color(0.03f, 0.1f, 0.35f, 0f));
            Image bot = UIFactory.Image(Root, "BottomShade", null, Color.white);
            UIFactory.Place(bot.rectTransform, new Vector2(0.5f, 0f), Vector2.zero, new Vector2(1200f, 560f), new Vector2(0.5f, 0f));
            bot.gameObject.AddComponent<UIGradient>().Set(new Color(0.03f, 0.1f, 0.35f, 0f), new Color(0.03f, 0.1f, 0.35f, 0.92f));

            _coins = UIFactory.CoinPill(Root, new Vector2(1f, 1f), new Vector2(-40f, -40f));
            MainMenuUI.StarPill(Root, new Vector2(0f, 1f), new Vector2(40f, -40f), out _stars);
            _title = UIFactory.Text(Root, "", 64f, new Color(1f, 0.84f, 0.3f));
            UIFactory.Place(_title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -200f), new Vector2(900f, 90f));
            _title.outlineWidth = 0.25f;
            _title.outlineColor = UITheme.Outline;

            UIButton play = UIFactory.Button(Root, "PLAY", UITheme.Green, new Vector2(560f, 150f), () => Game.Continue(), "play", 72f);
            UIFactory.Place(play.Rect, new Vector2(0.5f, 0f), new Vector2(0f, 345f), new Vector2(560f, 150f));
            _playLabel = UIFactory.Text(Root, "", 40f, Color.white);
            UIFactory.Place(_playLabel.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 460f), new Vector2(600f, 56f));
            _playLabel.outlineWidth = 0.2f; _playLabel.outlineColor = UITheme.Outline;

            const float y = 150f, d = 138f;
            UIButton lv = UIFactory.RoundButton(Root, "map", UITheme.Blue, d, () => UI.OpenPopup(UI.Levels), "Levels");
            UIFactory.Place(lv.Rect, new Vector2(0.09f, 0f), new Vector2(0f, y), new Vector2(d, d));
            UIButton daily = UIFactory.RoundButton(Root, "calendar", UITheme.Purple, d, () => Game.StartDailyChallenge(), "Daily");
            UIButton ta = UIFactory.RoundButton(Root, "bolt", UITheme.Red, d, () => Game.OpenTimeAttackPath(), "Time Attack");
            UIFactory.Place(ta.Rect, new Vector2(0.41f, 0f), new Vector2(0f, y), new Vector2(d, d));
            UIFactory.Place(daily.Rect, new Vector2(0.25f, 0f), new Vector2(0f, y), new Vector2(d, d));
            _reward = UIFactory.RoundButton(Root, "gift", UITheme.Orange, d, () => UI.OpenPopup(UI.DailyReward), "Reward");
            UIFactory.Place(_reward.Rect, new Vector2(0.59f, 0f), new Vector2(0f, y), new Vector2(d, d));
            UIButton ach = UIFactory.RoundButton(Root, "trophy", UITheme.Yellow, d, () => UI.OpenPopup(UI.Achievements), "Awards");
            UIFactory.Place(ach.Rect, new Vector2(0.75f, 0f), new Vector2(0f, y), new Vector2(d, d));
            UIButton set = UIFactory.RoundButton(Root, "gear", UITheme.Grey, d, () => UI.OpenPopup(UI.Settings), "Settings");
            UIFactory.Place(set.Rect, new Vector2(0.91f, 0f), new Vector2(0f, y), new Vector2(d, d));
        }

        protected override void OnShow()
        {
            _coins.SetImmediate(Game.Currency.Balance);
            Game.CoinsChanged -= OnCoins;
            Game.CoinsChanged += OnCoins;
            _highest = Game.Progress.HighestUnlockedLevel;
            _current = Game.Progress.CurrentLevel;
            _stars.text = Game.Data.TotalStars.ToString();
            _title.text = Game.AreaTheme(Progression.LevelCatalog.AreaOf(_current)).Title.ToUpperInvariant();
            _playLabel.text = "";
            _reward.SetBadge(Game.DailyReward.CanClaim ? "!" : null);
            _pathIdx = IndexOfLevel(_current);
            _maxIdx = IndexOfLevel(Mathf.Max(_highest, _current)) + Ahead;
            _content.sizeDelta = new Vector2(0f, YOf(_maxIdx) + 420f);
            foreach (RectTransform n in _nodes.Values) if (n != null) Destroy(n.gameObject);
            _nodes.Clear();
            Canvas.ForceUpdateCanvases();
            float viewH = _page.rect.height;
            float want = YOf(_pathIdx) - viewH * 0.52f;
            want = Mathf.Clamp(want, 0f, Mathf.Max(0f, _content.sizeDelta.y - viewH));
            _content.anchoredPosition = new Vector2(0f, -want);
            _lastOffset = -9999f;
            Refresh();
        }

        protected override void OnHide() => Game.CoinsChanged -= OnCoins;

        private void OnCoins(long v)
        {
            _coins.SetTarget(v);
            _reward.SetBadge(Game.DailyReward.CanClaim ? "!" : null);
        }

        protected override void Update()
        {
            base.Update();
            if (!IsVisible) return;
            float off = -_content.anchoredPosition.y;
            if (Mathf.Abs(off - _lastOffset) > 150f) Refresh();
        }

        public override bool OnBack() => false;

        private void Refresh()
        {
            float viewH = _page.rect.height;
            float off = -_content.anchoredPosition.y;
            _lastOffset = off;
            float lo = off - 900f, hi = off + viewH + 900f;
            int first = Mathf.Max(1, Mathf.FloorToInt((lo - Base) / (Gap + GiftRoom * 2f / (GiftEvery + 1)) - 2f));
            int last = Mathf.Min(_maxIdx, Mathf.CeilToInt((hi - Base) / Gap) + 1);
            var drop = new List<int>();
            foreach (var kv in _nodes) if (kv.Key < first || kv.Key > last) drop.Add(kv.Key);
            foreach (int k in drop) { if (_nodes[k] != null) Destroy(_nodes[k].gameObject); _nodes.Remove(k); }
            for (int i = first; i <= last; i++) if (!_nodes.ContainsKey(i)) _nodes[i] = MakeStop(i);
            DrawPath(lo, hi);
        }

        private void DrawPath(float lo, float hi)
        {
            float y0 = Mathf.Max(lo, YOf(1) - Gap * 0.6f), y1 = Mathf.Min(hi, YOf(_maxIdx));
            float fadeStart = YOf(_pathIdx + 3), fadeEnd = YOf(_pathIdx + Ahead);
            int nb = 0, nd = 0;
            for (float y = y0; y <= y1; y += 22f)
            {
                float a = Mathf.Clamp01((fadeEnd - y) / Mathf.Max(1f, fadeEnd - fadeStart));
                if (y < fadeStart) a = 1f;
                Image b = Pooled(_band, nb++, TextureFactory.Circle);
                Place(b, XOf(y), y, 84f);
                b.color = new Color(1f, 1f, 1f, 0.11f * a);
            }
            for (float y = y0; y <= y1; y += 34f)
            {
                float a = Mathf.Clamp01((fadeEnd - y) / Mathf.Max(1f, fadeEnd - fadeStart));
                if (y < fadeStart) a = 1f;
                Image dd = Pooled(_dots, nd++, TextureFactory.Circle);
                Place(dd, XOf(y), y, 13f);
                dd.color = new Color(0.8f, 0.92f, 1f, 0.75f * a);
            }
            for (int i = nb; i < _band.Count; i++) _band[i].gameObject.SetActive(false);
            for (int i = nd; i < _dots.Count; i++) _dots[i].gameObject.SetActive(false);
        }

        private Image Pooled(List<Image> pool, int i, Sprite sprite)
        {
            if (i >= pool.Count)
            {
                Image img = UIFactory.Image(_content, "P", sprite, Color.white);
                img.raycastTarget = false;
                img.transform.SetAsFirstSibling();
                pool.Add(img);
            }
            pool[i].gameObject.SetActive(true);
            return pool[i];
        }

        private static void Place(Image img, float x, float y, float size) =>
            UIFactory.Place(img.rectTransform, Vector2.zero, new Vector2(x, y), new Vector2(size, size), new Vector2(0.5f, 0.5f));

        private RectTransform MakeStop(int idx)
        {
            float y = YOf(idx), x = XOf(y);
            if (IsGift(idx)) return MakeGift(idx / (GiftEvery + 1), x, y);
            int level = LevelOfIndex(idx);
            bool done = Game.Progress.IsCompleted(level);
            bool cur = level == _current && !done;
            bool locked = !done && !cur && level > _highest;
            float r = cur ? 100f : 62f;
            RectTransform root = UIFactory.Rect("Stop" + level, _content);
            UIFactory.Place(root, Vector2.zero, new Vector2(x, y), new Vector2(r * 2f, r * 2f), new Vector2(0.5f, 0.5f));
            float fade = 1f - Mathf.Clamp01((idx - (_pathIdx + 3)) / (float)(Ahead - 3));
            if (idx <= _pathIdx + 3) fade = 1f;
            root.gameObject.AddComponent<CanvasGroup>().alpha = fade;

            Image halo = null;
            if (cur)
            {
                halo = UIFactory.Image(root, "Halo", TextureFactory.Circle, new Color(0.75f, 1f, 0.6f, 0.28f));
                UIFactory.Place(halo.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(r * 3.6f, r * 3.6f));
            }
            Color body = done ? new Color(0.28f, 0.58f, 1f) : cur ? UITheme.Green : new Color(0.5f, 0.55f, 0.72f);
            Image shadow = UIFactory.Image(root, "Shadow", TextureFactory.Circle, new Color(0f, 0.04f, 0.3f, 0.5f));
            UIFactory.Place(shadow.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(4f, -10f), new Vector2(r * 2f, r * 2f));
            Image ring = UIFactory.Image(root, "Ring", TextureFactory.Circle, new Color(1f, 1f, 1f, 0.95f));
            UIFactory.Place(ring.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(r * 2f, r * 2f));
            Image disc = UIFactory.Image(root, "Disc", TextureFactory.Circle, body);
            UIFactory.Place(disc.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(r * 2f - 12f, r * 2f - 12f));
            Image shine = UIFactory.Image(root, "Shine", TextureFactory.Circle, new Color(1f, 1f, 1f, 0.22f));
            UIFactory.Place(shine.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, r * 0.28f), new Vector2(r * 1.5f, r * 1.1f));
            ring.raycastTarget = true;
            Button btn = root.gameObject.AddComponent<Button>();
            btn.transition = Selectable.Transition.None;
            btn.targetGraphic = ring;
            int lv = level;
            btn.onClick.AddListener(() => OnStop(lv));

            if (done)
            {
                string oname = LevelsUI.ObjectName(level);
                Sprite sp = LevelsUI.SpriteFor(PuzzleSlug(oname));
                if (sp != null)
                {
                    Image im = UIFactory.Image(root, "Obj", sp, Color.white);
                    UIFactory.Place(im.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, -2f), new Vector2(r * 1.55f, r * 1.55f));
                    im.preserveAspect = true;
                }
                else
                {
                    var nm = UIFactory.Text(root, oname, 24f, Color.white);
                    UIFactory.Place(nm.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(r * 1.6f, 70f));
                }
                Game.Data.LevelStars.TryGetValue(level, out int st);
                for (int i = 0; i < 3; i++)
                {
                    Image s = UIFactory.Image(root, "Star" + i, TextureFactory.StarSprite, i < st ? Color.white : new Color(0.2f, 0.25f, 0.5f, 0.8f));
                    UIFactory.Place(s.rectTransform, new Vector2(0.5f, 1f), new Vector2((i - 1) * 46f, 8f + (i == 1 ? 12f : 0f)), new Vector2(52f, 52f));
                }
            }
            else if (cur)
            {
                var q = UIFactory.Text(root, "?", 130f, Color.white);
                UIFactory.Place(q.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 4f), new Vector2(r * 1.6f, r * 1.6f));
                q.outlineWidth = 0.2f; q.outlineColor = UITheme.Outline;
            }
            else
            {
                var n = UIFactory.Text(root, level.ToString(), 44f, new Color(1f, 1f, 1f, 0.85f));
                UIFactory.Place(n.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(r * 1.6f, 70f));
            }
            if (!locked)
            {
                Image pill = UIFactory.Image(root, "NumBg", TextureFactory.RoundedRect, new Color(0.05f, 0.16f, 0.55f, 0.95f), true);
                UIFactory.Place(pill.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, -30f), new Vector2(cur ? 130f : 100f, 46f));
                var num = UIFactory.Text(root, level.ToString(), cur ? 36f : 30f, Color.white);
                UIFactory.Place(num.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, -30f), new Vector2(130f, 46f));
            }
            return root;
        }

        private static string PuzzleSlug(string objectName) => Gameplay.PuzzleManager.SlugOf(objectName);

        private RectTransform MakeGift(int k, float x, float y)
        {
            string key = "pathgift_" + k;
            bool reached = Game.Progress.IsCompleted(k * GiftEvery);
            bool claimed = Game.Data.ClaimedRewards.Contains(key);
            RectTransform root = UIFactory.Rect("Gift" + k, _content);
            UIFactory.Place(root, Vector2.zero, new Vector2(x, y), new Vector2(210f, 210f), new Vector2(0.5f, 0.5f));
            Image halo = UIFactory.Image(root, "Halo", TextureFactory.Circle, new Color(1f, 0.85f, 0.35f, reached && !claimed ? 0.32f : 0.14f));
            UIFactory.Place(halo.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(270f, 270f));
            Image im = UIFactory.Image(root, "Gift", LevelsUI.SpriteFor("gift"), reached ? Color.white : new Color(1f, 1f, 1f, 0.45f));
            UIFactory.Place(im.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(180f, 180f));
            im.preserveAspect = true;
            im.raycastTarget = true;
            Button btn = root.gameObject.AddComponent<Button>();
            btn.transition = Selectable.Transition.None;
            btn.targetGraphic = im;
            btn.onClick.AddListener(() => OnGift(k));
            Image pill = UIFactory.Image(root, "Pill", TextureFactory.RoundedRect, new Color(1f, 0.62f, 0.1f, 0.95f), true);
            UIFactory.Place(pill.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, 38f), new Vector2(340f, 58f));
            var t = UIFactory.Text(root, claimed ? "PART " + (k + 1) + "  •  OPENED" : "PART " + (k + 1) + "  •  FREE GIFT", 28f, Color.white);
            UIFactory.Place(t.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, 38f), new Vector2(340f, 58f));
            return root;
        }

        private void OnGift(int k)
        {
            string key = "pathgift_" + k;
            if (!Game.Progress.IsCompleted(k * GiftEvery)) { UI.Toast("Clear level " + k * GiftEvery + " to open this gift"); return; }
            if (Game.Data.ClaimedRewards.Contains(key)) { UI.Toast("Gift already opened"); return; }
            if (Game.ClaimPathGift(key, GiftCoins)) { UI.Toast("+" + GiftCoins + " coins!"); _lastOffset = -9999f; foreach (RectTransform n in _nodes.Values) if (n != null) Destroy(n.gameObject); _nodes.Clear(); Refresh(); }
        }

        private void OnStop(int level)
        {
            if (Game.Progress.IsCompleted(level)) Game.ReplayLevel(level);
            else if (level == _current) Game.Continue();
            else UI.Toast("Finish level " + (level - 1) + " first");
        }
    }
}