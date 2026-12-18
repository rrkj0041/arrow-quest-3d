using System.Collections.Generic;
using ArrowQuest.Progression;
using ArrowQuest.Visuals;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ArrowQuest.UI
{
    /// <summary>
    /// Achievements list plus a Leaderboard tab. No online provider is configured, so the
    /// leaderboard tab says so and shows only the player's own real stats (no fake entries).
    /// </summary>
    public sealed class AchievementsUI : UIScreen
    {
        private sealed class Row
        {
            public Image Bg, Icon;
            public TextMeshProUGUI Title, Desc, Reward;
            public RectTransform Fill;
        }

        private readonly List<Row> _rows = new List<Row>();
        private RectTransform _achievementsPage, _leaderboardPage;
        private UIButton _tabA, _tabL;
        private TextMeshProUGUI _stats, _boardStatus;

        public override bool IsPopup => true;

        protected override void Build()
        {
            RectTransform panel = PopupFrame.Build(Root, "AWARDS", new Vector2(940f, 1500f), () => UI.ClosePopup(this), out _);
            PopTarget = panel;

            _tabA = UIFactory.Button(panel, "ACHIEVEMENTS", UITheme.Purple, new Vector2(400f, 100f), () => ShowTab(false), null, 34f);
            UIFactory.Place(_tabA.Rect, new Vector2(0.5f, 1f), new Vector2(-210f, -150f), new Vector2(400f, 100f));
            _tabL = UIFactory.Button(panel, "LEADERBOARD", UITheme.Purple, new Vector2(400f, 100f), () => ShowTab(true), null, 34f);
            UIFactory.Place(_tabL.Rect, new Vector2(0.5f, 1f), new Vector2(210f, -150f), new Vector2(400f, 100f));

            _achievementsPage = UIFactory.Rect("Achievements", panel);
            UIFactory.Stretch(_achievementsPage, 30, 30, 220, 40);
            List<AchievementDefinition> all = AchievementManager.All;
            const float rowH = 150f;
            // Scrolling list: 18 achievements do not fit on one screen.
            _achievementsPage.gameObject.AddComponent<RectMask2D>();
            Image hit = _achievementsPage.gameObject.AddComponent<Image>();
            hit.color = new Color(0f, 0f, 0f, 0f); // catches drags between rows
            RectTransform content = UIFactory.Rect("Content", _achievementsPage);
            content.anchorMin = new Vector2(0f, 1f); content.anchorMax = new Vector2(1f, 1f); content.pivot = new Vector2(0.5f, 1f);
            content.offsetMin = new Vector2(0f, -all.Count * rowH); content.offsetMax = Vector2.zero;
            var scroll = _achievementsPage.gameObject.AddComponent<ScrollRect>();
            scroll.content = content;
            scroll.viewport = _achievementsPage;
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 40f;
            for (int i = 0; i < all.Count; i++)
            {
                var r = new Row();
                r.Bg = UIFactory.Image(content, "Row" + i, TextureFactory.RoundedRect, UITheme.PanelDark, true);
                RectTransform rt = r.Bg.rectTransform;
                rt.anchorMin = new Vector2(0f, 1f); rt.anchorMax = new Vector2(1f, 1f); rt.pivot = new Vector2(0.5f, 1f);
                rt.offsetMin = new Vector2(0f, -(i + 1) * rowH + 10f);
                rt.offsetMax = new Vector2(0f, -i * rowH);
                r.Icon = UIFactory.Image(rt, "Icon", TextureFactory.Icon("trophy"), Color.white);
                UIFactory.Place(r.Icon.rectTransform, new Vector2(0f, 0.5f), new Vector2(70f, 0f), new Vector2(rowH * 0.6f, rowH * 0.6f));
                r.Title = UIFactory.Text(rt, all[i].Title, 40f, Color.white, TextAlignmentOptions.Left);
                UIFactory.Place(r.Title.rectTransform, new Vector2(0f, 1f), new Vector2(140f, -rowH * 0.27f), new Vector2(520f, 50f), new Vector2(0f, 0.5f));
                r.Desc = UIFactory.Text(rt, all[i].Description, 28f, UITheme.TextSoft, TextAlignmentOptions.Left, false);
                UIFactory.Place(r.Desc.rectTransform, new Vector2(0f, 1f), new Vector2(140f, -rowH * 0.55f), new Vector2(560f, 40f), new Vector2(0f, 0.5f));
                RectTransform bar = UIFactory.Rect("Bar", rt);
                UIFactory.Place(bar, new Vector2(0f, 0f), new Vector2(140f, 22f), new Vector2(520f, 16f), new Vector2(0f, 0.5f));
                Image bbg = UIFactory.Image(bar, "Bg", TextureFactory.RoundedRect, new Color(1f, 1f, 1f, 0.15f), true);
                UIFactory.Stretch(bbg.rectTransform);
                Image fill = UIFactory.Image(bar, "Fill", TextureFactory.RoundedRect, UITheme.Yellow, true);
                r.Fill = fill.rectTransform;
                r.Fill.anchorMin = Vector2.zero; r.Fill.anchorMax = new Vector2(0f, 1f); r.Fill.pivot = new Vector2(0f, 0.5f);
                r.Fill.offsetMin = Vector2.zero; r.Fill.offsetMax = Vector2.zero;
                string reward = "+" + all[i].CoinReward + (all[i].GemReward > 0 ? "\n+" + all[i].GemReward + " gems" : "");
                r.Reward = UIFactory.Text(rt, reward, 32f, UITheme.Gold);
                UIFactory.Place(r.Reward.rectTransform, new Vector2(1f, 0.5f), new Vector2(-90f, 0f), new Vector2(160f, 100f));
                _rows.Add(r);
            }

            _leaderboardPage = UIFactory.Rect("Leaderboard", panel);
            UIFactory.Stretch(_leaderboardPage, 40, 40, 240, 60);
            Image podium = UIFactory.Image(_leaderboardPage, "Podium", TextureFactory.Icon("podium"), Color.white);
            UIFactory.Place(podium.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -110f), new Vector2(200f, 200f));
            _boardStatus = UIFactory.Text(_leaderboardPage, "", 34f, Color.white, TextAlignmentOptions.Center, false);
            UIFactory.Place(_boardStatus.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -300f), new Vector2(820f, 140f));
            TextMeshProUGUI yours = UIFactory.Heading(_leaderboardPage, "YOUR STATS", UITheme.FontLarge, UITheme.Heading);
            UIFactory.Place(yours.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -440f), new Vector2(700f, 80f));
            _stats = UIFactory.Text(_leaderboardPage, "", 40f, Color.white, TextAlignmentOptions.Center, false);
            UIFactory.Place(_stats.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -680f), new Vector2(800f, 380f));
        }

        private void ShowTab(bool leaderboard)
        {
            _achievementsPage.gameObject.SetActive(!leaderboard);
            _leaderboardPage.gameObject.SetActive(leaderboard);
            // The open tab is drawn bright, the other one dimmed (both stay clickable).
            _tabA.SetInteractable(true); _tabL.SetInteractable(true);
            Fade(leaderboard ? _tabA : _tabL);
            if (leaderboard) RefreshLeaderboard();
        }

        private static void Fade(UIButton b)
        {
            Color c = b.Background.color;
            b.Background.color = new Color(c.r, c.g, c.b, 0.45f);
        }

        protected override void OnShow()
        {
            List<AchievementDefinition> all = AchievementManager.All;
            for (int i = 0; i < all.Count && i < _rows.Count; i++)
            {
                bool unlocked = Game.Achievements.IsUnlocked(all[i].Id);
                (int cur, int target) = all[i].Progress != null ? all[i].Progress(Game.Data) : (unlocked ? 1 : 0, 1);
                float k = unlocked ? 1f : Mathf.Clamp01(target > 0 ? cur / (float)target : 0f);
                Row r = _rows[i];
                r.Fill.sizeDelta = new Vector2(520f * k, 0f);
                r.Icon.color = unlocked ? UITheme.Gold : new Color(1f, 1f, 1f, 0.3f);
                r.Bg.color = unlocked ? UITheme.Darken(UITheme.Purple, 0.75f) : UITheme.PanelDark;
                r.Desc.text = unlocked ? all[i].Description + "  (done)" : $"{all[i].Description}  ({Mathf.Min(cur, target)}/{target})";
            }
            ShowTab(false);
        }

        private void RefreshLeaderboard()
        {
            var board = Game.Leaderboard;
            _boardStatus.text = board != null && board.IsOnline
                ? "Loading online rankings..."
                : "Online leaderboard is not connected yet.\nOnly your own progress is shown.";
            PlayerStats();
        }

        private void PlayerStats()
        {
            var d = Game.Data;
            _stats.text =
                $"Total stars: {d.TotalStars}\n" +
                $"Levels cleared: {d.LevelStars.Count}/{LevelCatalog.TotalLevels}\n" +
                $"3-star levels: {d.ThreeStarLevels}\n" +
                $"Arrows cleared: {d.TotalArrowsCleared}\n" +
                $"Daily challenges: {d.DailyChallengesCompleted} (best streak {d.BestDailyStreak})\n" +
                $"Time Attack best: {d.TimeAttackBest}\n" +
                $"Bosses beaten: {d.BossLevelsCleared}";
        }
    }
}
