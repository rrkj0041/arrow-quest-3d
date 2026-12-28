using ArrowQuest.Progression;
using ArrowQuest.Visuals;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ArrowQuest.UI
{
    /// <summary>
    /// Main menu over the live 3D Snow Valley: logo, Play/Continue, Worlds, Daily Challenge,
    /// Daily Reward, Achievements, Settings, coin balance, star progress and a quick sound toggle.
    /// </summary>
    public sealed class MainMenuUI : UIScreen
    {
        private CoinCounter _coins;
        private UIButton _play;
        private UIButton _continue;
        private UIButton _daily;
        private UIButton _timeAttack;
        private UIButton _weekly;
        private UIButton _reward;
        private UIButton _sound;
        private TextMeshProUGUI _progress;
        private TextMeshProUGUI _stars;
        private RectTransform _logo;

        protected override void Build()
        {
            // Soft vignette so the 3D background stays visible but text stays readable.
            Image top = UIFactory.Image(Root, "TopShade", null, Color.white);
            UIFactory.Stretch(top.rectTransform);
            top.gameObject.AddComponent<UIGradient>().Set(new Color(0.05f, 0.2f, 0.5f, 0.2f), new Color(0.04f, 0.13f, 0.38f, 0.72f));

            _coins = UIFactory.CoinPill(Root, new Vector2(1f, 1f), new Vector2(-40f, -40f));
            RectTransform starPill = StarPill(Root, new Vector2(0f, 1f), new Vector2(40f, -40f), out _stars);

            _logo = UIFactory.Image(Root, "Logo", TextureFactory.Logo, Color.white).rectTransform;
            UIFactory.Place(_logo, new Vector2(0.5f, 0.78f), Vector2.zero, new Vector2(360f, 360f));
            SplashUI.TitleBlock(Root, new Vector2(0.5f, 0.64f));

            _progress = UIFactory.Text(Root, "", UITheme.FontSmall, Color.white);
            UIFactory.Place(_progress.rectTransform, new Vector2(0.5f, 0.555f), Vector2.zero, new Vector2(900f, 60f));
            _progress.outlineWidth = 0.2f;
            _progress.outlineColor = UITheme.Outline;

            _play = UIFactory.Button(Root, "PLAY", UITheme.Green, new Vector2(640f, 180f), () => Game.StartLevel(1), "play", 78f);
            UIFactory.Place(_play.Rect, new Vector2(0.5f, 0.45f), Vector2.zero, new Vector2(640f, 180f));
            if (Visuals.SampleLook.IsSampleBuild)
            {
                UIButton dense = UIFactory.Button(Root, "DENSE LEVEL 845", UITheme.Blue, new Vector2(560f, 80f), () => Game.PlayDenseSample(), "play", 36f);
                UIFactory.Place(dense.Rect, new Vector2(0.5f, 0.873f), Vector2.zero, new Vector2(560f, 80f));
                string[] megaNames = { "BIG 246", "HUGE 467", "GIANT 676" };
                for (int i = 0; i < megaNames.Length; i++)
                {
                    int idx = i;
                    UIButton mega = UIFactory.Button(Root, megaNames[i], UITheme.Blue, new Vector2(330f, 80f), () => Game.PlayMega(idx), "play", 32f);
                    UIFactory.Place(mega.Rect, new Vector2(0.5f, 0.915f), new Vector2((i - 1) * 345f, 0f), new Vector2(330f, 80f));
                }
            }
            _continue = UIFactory.Button(Root, "CONTINUE", UITheme.Green, new Vector2(640f, 180f), () => Game.Continue(), "play", 70f);
            UIFactory.Place(_continue.Rect, new Vector2(0.5f, 0.45f), Vector2.zero, new Vector2(640f, 180f));

            bool smp = Visuals.SampleLook.IsSampleBuild;
            UIButton worlds = UIFactory.Button(Root, smp ? "LEVELS" : "WORLDS", UITheme.Blue, new Vector2(640f, 130f), () => { if (smp) UI.OpenPopup(UI.Levels); else Game.OpenWorldSelect(); }, "map", UITheme.FontLarge);
            UIFactory.Place(worlds.Rect, new Vector2(0.5f, 0.355f), Vector2.zero, new Vector2(640f, 130f));
            _daily = UIFactory.Button(Root, "DAILY CHALLENGE", UITheme.Purple, new Vector2(640f, 120f), () => Game.StartDailyChallenge(), "calendar", UITheme.FontBody);
            UIFactory.Place(_daily.Rect, new Vector2(0.5f, 0.28f), Vector2.zero, new Vector2(640f, 120f));
            _timeAttack = UIFactory.Button(Root, "TIME ATTACK", UITheme.Red, new Vector2(400f, 110f), () => Game.StartTimeAttack(), "bolt", 36f);
            UIFactory.Place(_timeAttack.Rect, new Vector2(0.5f, 0.21f), new Vector2(-210f, 0f), new Vector2(400f, 110f));
            _weekly = UIFactory.Button(Root, "WEEKLY", UITheme.Orange, new Vector2(400f, 110f), () =>
            {
                if (!Progression.WeeklyEventManager.IsUnlocked(Game.Data.HighestUnlockedLevel))
                    UI.Toast($"Clear level {Progression.WeeklyEventManager.UnlockLevel} to unlock weekly events");
                else UI.OpenPopup(UI.WeeklyEvent);
            }, "trophy", 36f);
            UIFactory.Place(_weekly.Rect, new Vector2(0.5f, 0.21f), new Vector2(210f, 0f), new Vector2(400f, 110f));

            // Bottom row of round buttons.
            float y = 0.1f;
            _reward = UIFactory.RoundButton(Root, "gift", UITheme.Orange, 150f, () => UI.OpenPopup(UI.DailyReward), "Reward");
            UIFactory.Place(_reward.Rect, new Vector2(0.2f, y), Vector2.zero, new Vector2(150f, 150f));
            UIButton ach = UIFactory.RoundButton(Root, "trophy", UITheme.Yellow, 150f, () => UI.OpenPopup(UI.Achievements), "Awards");
            UIFactory.Place(ach.Rect, new Vector2(0.4f, y), Vector2.zero, new Vector2(150f, 150f));
            _sound = UIFactory.RoundButton(Root, "sound", UITheme.Cyan, 150f, ToggleSound, "Sound");
            UIFactory.Place(_sound.Rect, new Vector2(0.6f, y), Vector2.zero, new Vector2(150f, 150f));
            UIButton settings = UIFactory.RoundButton(Root, "gear", UITheme.Grey, 150f, () => UI.OpenPopup(UI.Settings), "Settings");
            UIFactory.Place(settings.Rect, new Vector2(0.8f, y), Vector2.zero, new Vector2(150f, 150f));
            _ = starPill;
        }

        public static RectTransform StarPill(Transform parent, Vector2 anchor, Vector2 pos, out TextMeshProUGUI label)
        {
            RectTransform rt = UIFactory.Rect("StarPill", parent);
            UIFactory.Place(rt, anchor, pos, new Vector2(280f, 96f), anchor);
            Image bg = UIFactory.Image(rt, "Bg", TextureFactory.RoundedRect, UITheme.PanelDark, true); UIFactory.Stretch(bg.rectTransform); UIFactory.Gloss(bg);
            UIFactory.Stretch(bg.rectTransform);
            Image star = UIFactory.Image(rt, "Star", TextureFactory.StarSprite, Color.white);
            UIFactory.Place(star.rectTransform, new Vector2(0f, 0.5f), new Vector2(46f, 2f), new Vector2(96f, 96f));
            label = UIFactory.Text(rt, "0", UITheme.FontBody, Color.white, TextAlignmentOptions.Right);
            UIFactory.Stretch(label.rectTransform, 100f, 30f, 6f, 6f);
            return rt;
        }

        protected override void OnShow()
        {
            _coins.SetImmediate(Game.Currency.Balance);
            Game.CoinsChanged -= OnCoins;
            Game.CoinsChanged += OnCoins;
            bool fresh = Game.Data.TotalLevelsCompleted == 0;
            _play.gameObject.SetActive(fresh);
            _continue.gameObject.SetActive(!fresh);
            int current = Game.Progress.CurrentLevel;
            int world = LevelCatalog.WorldOf(current);
            _continue.SetText("LEVEL " + current);
            _progress.text = $"{Game.Worlds[world].Title}: {Game.AreaTheme(LevelCatalog.AreaOf(current)).Title}  •  {Game.Data.LevelStars.Count}/{LevelCatalog.TotalLevels} cleared";
            _stars.text = Game.Data.TotalStars.ToString();
            int streak = Game.DailyChallenge.CurrentStreak;
            _daily.SetText(Game.DailyChallenge.CompletedToday ? (streak > 1 ? $"DAILY DONE!  {streak} DAYS" : "DAILY DONE!")
                         : streak > 0 ? $"DAILY  •  {streak} DAY STREAK" : "DAILY CHALLENGE");
            bool taOpen = Progression.TimeAttackSession.IsUnlocked(Game.Data.HighestUnlockedLevel);
            _timeAttack.SetText(taOpen ? (Game.Data.TimeAttackBest > 0 ? $"TIME ATTACK  {Game.Data.TimeAttackBest}" : "TIME ATTACK") : $"LEVEL {Progression.TimeAttackSession.UnlockLevel + 1}+");
            _timeAttack.Background.color = taOpen ? Color.white : new Color(0.55f, 0.62f, 0.85f, 0.85f);
            bool wkOpen = Progression.WeeklyEventManager.IsUnlocked(Game.Data.HighestUnlockedLevel);
            _weekly.SetText(wkOpen ? $"WEEKLY  {Game.Weekly.Cleared}/{Progression.WeeklyEventManager.LevelsPerWeek}" : $"LEVEL {Progression.WeeklyEventManager.UnlockLevel + 1}+");
            _weekly.Background.color = wkOpen ? Color.white : new Color(0.55f, 0.62f, 0.85f, 0.85f);
            RefreshBadges();
            RefreshSound();
        }

        /// <summary>The reward popup opens over the menu, so the badge must update when a claim pays out.</summary>
        private void RefreshBadges() => _reward.SetBadge(Game.DailyReward.CanClaim ? "!" : null);

        protected override void OnHide() => Game.CoinsChanged -= OnCoins;

        private void OnCoins(long v)
        {
            _coins.SetTarget(v);
            _coins.Pulse();
            RefreshBadges();
        }

        private void ToggleSound()
        {
            bool on = !(Game.Data.Settings.SoundOn && Game.Data.Settings.MusicOn);
            Game.SetSound(on);
            Game.SetMusic(on);
            RefreshSound();
        }

        private void RefreshSound()
        {
            bool on = Game.Data.Settings.SoundOn && Game.Data.Settings.MusicOn;
            _sound.Icon.color = on ? Color.white : new Color(1f, 1f, 1f, 0.35f);
            if (_sound.Label != null) _sound.Label.text = on ? "Sound" : "Muted";
        }

        protected override void Update()
        {
            base.Update();
            if (_logo != null) _logo.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(Time.unscaledTime * 1.2f) * 4f);
            Transform btn = _play.gameObject.activeSelf ? _play.transform : _continue.transform;
            float s = 1f + Mathf.Sin(Time.unscaledTime * 3f) * 0.025f;
            if (!UnityEngine.Input.GetMouseButton(0)) btn.localScale = new Vector3(s, s, 1f);
        }

        public override bool OnBack() => false;
    }
}
