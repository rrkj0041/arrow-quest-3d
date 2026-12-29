using System.Collections.Generic;
using ArrowQuest.Economy;
using ArrowQuest.Progression;
using ArrowQuest.Visuals;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ArrowQuest.UI
{
    /// <summary>
    /// Time Attack path (sample): a smooth winding path of numbered stops, open from the start.
    /// Same scrolling as the level path. A stop is passed by clearing its target number of boards
    /// before the clock runs out; a chest sits after every 5th stop. The path never shows how many
    /// stops there are (it fades out above the next few).
    /// </summary>
    public sealed class TimeAttackPathUI : UIScreen
    {
        private const float Gap = 225f, Amp = 240f, Wave = 1300f, Base = 250f;
        private const int Ahead = 8, Period = TimeAttackPath.ChestEvery + 1;
        private static readonly Color Accent = new Color(1f, 0.55f, 0.15f);

        private RectTransform _page, _content;
        private ScrollRect _scroll;
        private CoinCounter _coins;
        private TextMeshProUGUI _best, _goal;
        private readonly Dictionary<int, RectTransform> _nodes = new Dictionary<int, RectTransform>();
        private readonly List<Image> _band = new List<Image>(), _dots = new List<Image>();
        private int _passed, _current, _maxIdx, _pathIdx;
        private float _lastOffset = -9999f;

        private static float YOf(int idx) => Base + idx * Gap;
        private static float XOf(float y) => 540f + Amp * Mathf.Sin(y / Wave * 2f * Mathf.PI);
        private static bool IsChest(int idx) => idx % Period == 0;
        private static int StopOfIndex(int idx) => idx - idx / Period;
        private static int IndexOfStop(int stop) => stop + (stop - 1) / TimeAttackPath.ChestEvery;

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
            // Own canvas: scrolling only moves it, so the rest of the screen is not rebuilt every frame.
            _content.gameObject.AddComponent<Canvas>();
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

            Image top = UIFactory.Image(Root, "TopShade", null, Color.white);
            UIFactory.Place(top.rectTransform, new Vector2(0.5f, 1f), Vector2.zero, new Vector2(1200f, 330f), new Vector2(0.5f, 1f));
            top.gameObject.AddComponent<UIGradient>().Set(new Color(0.1f, 0.05f, 0.3f, 0.85f), new Color(0.1f, 0.05f, 0.3f, 0f));
            Image bot = UIFactory.Image(Root, "BottomShade", null, Color.white);
            UIFactory.Place(bot.rectTransform, new Vector2(0.5f, 0f), Vector2.zero, new Vector2(1200f, 560f), new Vector2(0.5f, 0f));
            bot.gameObject.AddComponent<UIGradient>().Set(new Color(0.1f, 0.05f, 0.3f, 0f), new Color(0.1f, 0.05f, 0.3f, 0.92f));

            _coins = UIFactory.CoinPill(Root, new Vector2(1f, 1f), new Vector2(-40f, -40f));
            Image bestBg = UIFactory.Image(Root, "BestBg", TextureFactory.RoundedRect, new Color(0.95f, 0.45f, 0.12f, 0.95f), true);
            UIFactory.Place(bestBg.rectTransform, new Vector2(0f, 1f), new Vector2(40f, -40f), new Vector2(300f, 84f), new Vector2(0f, 1f));
            _best = UIFactory.Text(Root, "", 36f, Color.white);
            UIFactory.Place(_best.rectTransform, new Vector2(0f, 1f), new Vector2(40f, -40f), new Vector2(300f, 84f), new Vector2(0f, 1f));
            TextMeshProUGUI title = UIFactory.Text(Root, "TIME ATTACK", 70f, new Color(1f, 0.78f, 0.3f));
            UIFactory.Place(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -200f), new Vector2(900f, 100f));
            title.outlineWidth = 0.25f; title.outlineColor = UITheme.Outline;

            UIButton start = UIFactory.Button(Root, "START", UITheme.Orange, new Vector2(560f, 150f), () => Game.StartTimeAttackStop(_passed + 1), "bolt", 72f);
            UIFactory.Place(start.Rect, new Vector2(0.5f, 0f), new Vector2(0f, 345f), new Vector2(560f, 150f));
            _goal = UIFactory.Text(Root, "", 38f, Color.white);
            UIFactory.Place(_goal.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 460f), new Vector2(900f, 56f));
            _goal.outlineWidth = 0.2f; _goal.outlineColor = UITheme.Outline;

            UIButton back = UIFactory.Button(Root, "BACK", UITheme.Purple, new Vector2(420f, 110f), () => Game.OpenMainMenu(), "home", 44f);
            UIFactory.Place(back.Rect, new Vector2(0.5f, 0f), new Vector2(0f, 150f), new Vector2(420f, 110f));
        }

        protected override void OnShow()
        {
            _coins.SetImmediate(Game.Currency.Balance);
            Game.CoinsChanged -= OnCoins;
            Game.CoinsChanged += OnCoins;
            _passed = Game.TaPassed;
            _current = _passed + 1;
            _best.text = "BEST " + Game.Data.TimeAttackBest;
            int target = TimeAttackPath.TargetBoards(_current);
            _goal.text = $"Stop {_current}: clear {target} boards in time";
            _pathIdx = IndexOfStop(_current);
            _maxIdx = _pathIdx + Ahead;
            _content.sizeDelta = new Vector2(0f, YOf(_maxIdx) + 420f);
            foreach (RectTransform n in _nodes.Values) if (n != null) Destroy(n.gameObject);
            _nodes.Clear();
            Canvas.ForceUpdateCanvases();
            float viewH = _page.rect.height;
            float want = Mathf.Clamp(YOf(_pathIdx) - viewH * 0.52f, 0f, Mathf.Max(0f, _content.sizeDelta.y - viewH));
            _content.anchoredPosition = new Vector2(0f, -want);
            _lastOffset = -9999f;
            Refresh();
        }

        protected override void OnHide() => Game.CoinsChanged -= OnCoins;

        private void OnCoins(long v) => _coins.SetTarget(v);

        protected override void Update()
        {
            base.Update();
            if (!IsVisible) return;
            float off = -_content.anchoredPosition.y;
            if (Mathf.Abs(off - _lastOffset) > 150f) Refresh();
        }

        public override bool OnBack() { Game.OpenMainMenu(); return true; }

        private void Refresh()
        {
            float viewH = _page.rect.height;
            float off = -_content.anchoredPosition.y;
            _lastOffset = off;
            float lo = off - 900f, hi = off + viewH + 900f;
            int first = Mathf.Max(1, Mathf.FloorToInt((lo - Base) / Gap) - 1);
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
                float a = y < fadeStart ? 1f : Mathf.Clamp01((fadeEnd - y) / Mathf.Max(1f, fadeEnd - fadeStart));
                Image b = Pooled(_band, nb++);
                Place(b, XOf(y), y, 84f);
                b.color = new Color(1f, 0.75f, 0.45f, 0.13f * a);
            }
            for (float y = y0; y <= y1; y += 34f)
            {
                float a = y < fadeStart ? 1f : Mathf.Clamp01((fadeEnd - y) / Mathf.Max(1f, fadeEnd - fadeStart));
                Image dd = Pooled(_dots, nd++);
                Place(dd, XOf(y), y, 13f);
                dd.color = new Color(1f, 0.9f, 0.75f, 0.75f * a);
            }
            for (int i = nb; i < _band.Count; i++) _band[i].gameObject.SetActive(false);
            for (int i = nd; i < _dots.Count; i++) _dots[i].gameObject.SetActive(false);
        }

        private Image Pooled(List<Image> pool, int i)
        {
            if (i >= pool.Count)
            {
                Image img = UIFactory.Image(_content, "P", TextureFactory.Circle, Color.white);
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
            if (IsChest(idx)) return MakeChest(idx / Period, x, y, idx);
            int stop = StopOfIndex(idx);
            int stars = Game.TaStopStars(stop);
            bool done = stars > 0, cur = stop == _current, locked = !done && !cur;
            float r = cur ? 100f : 62f;
            RectTransform root = UIFactory.Rect("Stop" + stop, _content);
            UIFactory.Place(root, Vector2.zero, new Vector2(x, y), new Vector2(r * 2f, r * 2f), new Vector2(0.5f, 0.5f));
            float fade = idx <= _pathIdx + 3 ? 1f : 1f - Mathf.Clamp01((idx - (_pathIdx + 3)) / (float)(Ahead - 3));
            root.gameObject.AddComponent<CanvasGroup>().alpha = fade;

            if (cur)
            {
                Image halo = UIFactory.Image(root, "Halo", TextureFactory.Circle, new Color(1f, 0.8f, 0.4f, 0.3f));
                UIFactory.Place(halo.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(r * 3.6f, r * 3.6f));
                halo.raycastTarget = false;
            }
            Color body = done ? new Color(1f, 0.5f, 0.2f) : cur ? new Color(1f, 0.74f, 0.2f) : new Color(0.5f, 0.55f, 0.72f);
            Image shadow = UIFactory.Image(root, "Shadow", TextureFactory.Circle, new Color(0.1f, 0f, 0.25f, 0.5f));
            UIFactory.Place(shadow.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(4f, -10f), new Vector2(r * 2f, r * 2f));
            shadow.raycastTarget = false;
            Image ring = UIFactory.Image(root, "Ring", TextureFactory.Circle, new Color(1f, 1f, 1f, 0.95f));
            UIFactory.Place(ring.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(r * 2f, r * 2f));
            Image disc = UIFactory.Image(root, "Disc", TextureFactory.Circle, body);
            UIFactory.Place(disc.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(r * 2f - 12f, r * 2f - 12f));
            disc.raycastTarget = false;
            Image shine = UIFactory.Image(root, "Shine", TextureFactory.Circle, new Color(1f, 1f, 1f, 0.22f));
            UIFactory.Place(shine.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, r * 0.28f), new Vector2(r * 1.5f, r * 1.1f));
            shine.raycastTarget = false;
            ring.raycastTarget = true;
            Button btn = root.gameObject.AddComponent<Button>();
            btn.transition = Selectable.Transition.None;
            btn.targetGraphic = ring;
            int s = stop;
            btn.onClick.AddListener(() => OnStop(s));

            Image bolt = UIFactory.Image(root, "Bolt", TextureFactory.Icon("bolt"), locked ? new Color(1f, 1f, 1f, 0.5f) : Color.white);
            UIFactory.Place(bolt.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(r * 1.1f, r * 1.1f));
            bolt.raycastTarget = false;
            if (done)
                for (int i = 0; i < 3; i++)
                {
                    Image st = UIFactory.Image(root, "Star" + i, TextureFactory.StarSprite, i < stars ? Color.white : new Color(0.25f, 0.2f, 0.4f, 0.8f));
                    UIFactory.Place(st.rectTransform, new Vector2(0.5f, 1f), new Vector2((i - 1) * 46f, 8f + (i == 1 ? 12f : 0f)), new Vector2(52f, 52f));
                    st.raycastTarget = false;
                }
            Image pill = UIFactory.Image(root, "NumBg", TextureFactory.RoundedRect, new Color(0.25f, 0.08f, 0.45f, 0.95f), true);
            UIFactory.Place(pill.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, -30f), new Vector2(cur ? 130f : 100f, 46f));
            pill.raycastTarget = false;
            var num = UIFactory.Text(root, stop.ToString(), cur ? 36f : 30f, Color.white);
            UIFactory.Place(num.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, -30f), new Vector2(130f, 46f));
            num.raycastTarget = false;

            // Reward tag on the side the path leaves free.
            if (!done)
            {
                float side = x > 540f ? -1f : 1f;
                Image tag = UIFactory.Image(root, "Reward", TextureFactory.RoundedRect, new Color(1f, 0.62f, 0.1f, 0.95f), true);
                UIFactory.Place(tag.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(side * (r + 120f), 0f), new Vector2(170f, 54f));
                tag.raycastTarget = false;
                var rt = UIFactory.Text(root, "+" + TimeAttackPath.CoinsFor(stop, 1), 28f, Color.white);
                UIFactory.Place(rt.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(side * (r + 120f), 0f), new Vector2(170f, 54f));
                rt.raycastTarget = false;
            }
            return root;
        }

        private RectTransform MakeChest(int k, float x, float y, int idx)
        {
            bool reached = _passed >= k * TimeAttackPath.ChestEvery;
            bool claimed = Game.Data.ClaimedRewards.Contains(TimeAttackPath.ChestKey(k));
            RectTransform root = UIFactory.Rect("Chest" + k, _content);
            UIFactory.Place(root, Vector2.zero, new Vector2(x, y), new Vector2(210f, 210f), new Vector2(0.5f, 0.5f));
            float fade = idx <= _pathIdx + 3 ? 1f : 1f - Mathf.Clamp01((idx - (_pathIdx + 3)) / (float)(Ahead - 3));
            root.gameObject.AddComponent<CanvasGroup>().alpha = fade;
            Image halo = UIFactory.Image(root, "Halo", TextureFactory.Circle, new Color(1f, 0.85f, 0.35f, reached && !claimed ? 0.32f : 0.14f));
            UIFactory.Place(halo.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(270f, 270f));
            halo.raycastTarget = false;
            Image im = UIFactory.Image(root, "Chest", LevelsUI.SpriteFor("gift"), reached ? Color.white : new Color(1f, 1f, 1f, 0.45f));
            float sz = TimeAttackPath.IsBigChest(k) ? 200f : 160f;
            UIFactory.Place(im.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(sz, sz));
            im.preserveAspect = true;
            im.raycastTarget = true;
            Button btn = root.gameObject.AddComponent<Button>();
            btn.transition = Selectable.Transition.None;
            btn.targetGraphic = im;
            btn.onClick.AddListener(() => OnChest(k));
            Image pill = UIFactory.Image(root, "Pill", TextureFactory.RoundedRect, new Color(1f, 0.62f, 0.1f, 0.95f), true);
            UIFactory.Place(pill.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, -6f), new Vector2(400f, 58f));
            pill.raycastTarget = false;
            var t = UIFactory.Text(root, claimed ? "CHEST  •  OPENED" : $"CHEST  +{TimeAttackPath.ChestCoins(k)}  +{TimeAttackPath.ChestGems(k)} GEMS{(TimeAttackPath.IsBigChest(k) ? " +HINT" : "")}", 26f, Color.white);
            UIFactory.Place(t.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, -6f), new Vector2(400f, 58f));
            t.raycastTarget = false;
            return root;
        }

        private void RebuildNodes()
        {
            _lastOffset = -9999f;
            foreach (RectTransform n in _nodes.Values) if (n != null) Destroy(n.gameObject);
            _nodes.Clear();
            Refresh();
        }

        private void OnChest(int k)
        {
            if (Game.Data.ClaimedRewards.Contains(TimeAttackPath.ChestKey(k))) { UI.Toast("Chest already opened"); return; }
            if (_passed < k * TimeAttackPath.ChestEvery) { UI.Toast("Pass stop " + k * TimeAttackPath.ChestEvery + " to open this chest"); return; }
            if (Game.ClaimTaChest(k)) { UI.Toast($"+{TimeAttackPath.ChestCoins(k)} coins, +{TimeAttackPath.ChestGems(k)} gems{(TimeAttackPath.IsBigChest(k) ? ", +1 hint" : "")}!"); RebuildNodes(); }
        }

        private void OnStop(int stop)
        {
            if (stop <= _current) Game.StartTimeAttackStop(stop);
            else UI.Toast("Pass stop " + (stop - 1) + " first");
        }
    }
}
