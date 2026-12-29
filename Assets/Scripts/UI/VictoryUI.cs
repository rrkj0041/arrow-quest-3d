using System.Collections;
using ArrowQuest.Audio;
using ArrowQuest.Core;
using ArrowQuest.Gameplay;
using ArrowQuest.Visuals;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ArrowQuest.UI
{
    /// <summary>
    /// "LEVEL CLEARED!" screen: stars pop in one by one, reward lines, coins fly to the
    /// counter, then Next / Retry / Map buttons.
    /// </summary>
    public sealed class VictoryUI : UIScreen
    {
        private LevelResult _result;
        private RectTransform _panel;
        private Image _rays;
        private Image[] _stars;
        private TextMeshProUGUI _heading, _sub, _rewardText, _extra;
        private CoinCounter _coins;
        private UIButton _next, _retry, _map, _share;
        private Coroutine _sequence;
        private UIButton _x3;
        private bool _x3Done;

        /// <summary>Rewarded "claim x3": two more helpings of the level reward. Button only exists while the ad switch is on.</summary>
        private void ClaimX3()
        {
            if (_x3Done || _result.IsDaily || _result.IsWeekly || _result.Reward.Total <= 0) return;
            if (!Game.Ads.CanShowRewarded) { Game.UI.Toast("No video ready, try again"); return; }
            Game.Ads.ShowRewarded(earned =>
            {
                if (!earned || _x3Done) return;
                _x3Done = true;
                Game.Currency.Earn(_result.Reward.Total * 2, Economy.CoinSource.DoubleReward);
                _coins.SetTarget(Game.Currency.Balance);
                _x3.gameObject.SetActive(false);
            });
        }

        protected override void Build()
        {
            // Light dim: the revealed 3D picture floats above the panel and should stay bright.
            Image dim = UIFactory.Image(Root, "Dim", null, new Color(0.02f, 0.06f, 0.18f, 0.22f));
            UIFactory.Stretch(dim.rectTransform, -400, -400, -400, -400);
            dim.raycastTarget = true;
            _coins = UIFactory.CoinPill(Root, new Vector2(1f, 1f), new Vector2(-36f, -48f));

            _rays = UIFactory.Image(Root, "Rays", TextureFactory.Rays, new Color(1f, 0.95f, 0.6f, 0.07f)); // very faint: they are drawn over the 3D picture
            UIFactory.Place(_rays.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 500f), new Vector2(1300f, 1300f));
            _rays.raycastTarget = false;

            // The panel sits low so the 3D picture model can be admired above it.
            _panel = UIFactory.Panel(Root, new Vector2(900f, 1060f), UITheme.PanelTop, UITheme.PanelBottom);
            UIFactory.Place(_panel, new Vector2(0.5f, 0.5f), new Vector2(0f, -395f), new Vector2(900f, 1060f));
            PopTarget = _panel;

            Image ribbon = UIFactory.Image(_panel, "Ribbon", TextureFactory.RoundedRect, Color.white, true);
            UIFactory.Place(ribbon.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, 10f), new Vector2(860f, 160f));
            ribbon.gameObject.AddComponent<UIGradient>().Set(UITheme.Lighten(UITheme.Ribbon, 0.25f), UITheme.Darken(UITheme.Ribbon, 0.85f));
            _heading = UIFactory.Heading(ribbon.rectTransform, "LEVEL CLEARED!", UITheme.FontTitle, Color.white);
            UIFactory.Stretch(_heading.rectTransform, 30, 30, 14, 26);

            RectTransform starRow = UIFactory.Rect("Stars", _panel);
            UIFactory.Place(starRow, new Vector2(0.5f, 1f), new Vector2(0f, -250f), new Vector2(700f, 220f));
            _stars = UIFactory.Stars(starRow, 190f, 20f, 40f);

            _sub = UIFactory.Text(_panel, "", UITheme.FontBody, Color.white);
            UIFactory.Place(_sub.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -430f), new Vector2(800f, 64f));
            _rewardText = UIFactory.Text(_panel, "", UITheme.FontSmall, UITheme.TextSoft, TextAlignmentOptions.Center, false);
            _rewardText.enableAutoSizing = true; _rewardText.fontSizeMin = 28f; _rewardText.fontSizeMax = 46f;
            UIFactory.Place(_rewardText.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -585f), new Vector2(800f, 230f));
            _extra = UIFactory.Text(_panel, "", UITheme.FontSmall, UITheme.Gold);
            UIFactory.Place(_extra.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -726f), new Vector2(800f, 48f));

            _next = UIFactory.Button(_panel, "NEXT", UITheme.Green, new Vector2(640f, 160f), () => Game.NextLevel(), "play", 64f);
            UIFactory.Place(_next.Rect, new Vector2(0.5f, 0f), new Vector2(0f, 230f), new Vector2(640f, 160f));
            _x3 = UIFactory.Button(_panel, "CLAIM x3  (video)", UITheme.Orange, new Vector2(560f, 110f), ClaimX3, "play", 40f);
            UIFactory.Place(_x3.Rect, new Vector2(0.5f, 0f), new Vector2(0f, 400f), new Vector2(560f, 110f));
            _x3.gameObject.SetActive(false);
            _retry = UIFactory.RoundButton(_panel, "restart", UITheme.Purple, 120f, () => Game.RetryLevel());
            UIFactory.Place(_retry.Rect, new Vector2(0.5f, 0f), new Vector2(-170f, 85f), new Vector2(120f, 120f));
            _map = UIFactory.RoundButton(_panel, "map", UITheme.Blue, 120f, () => Game.QuitToMap());
            UIFactory.Place(_map.Rect, new Vector2(0.5f, 0f), new Vector2(0f, 85f), new Vector2(120f, 120f));
            _share = UIFactory.RoundButton(_panel, "globe", UITheme.Cyan, 120f, () => Game.ShareResult());
            UIFactory.Place(_share.Rect, new Vector2(0.5f, 0f), new Vector2(170f, 85f), new Vector2(120f, 120f));
        }

        public void Present(LevelResult result) => _result = result;

        protected override void OnShow()
        {
            long gained = _result.IsDaily ? _result.DailyCoins + _result.AchievementCoins
                        : _result.IsWeekly ? _result.WeeklyCoins + _result.AchievementCoins
                        : _result.Reward.Total + _result.AchievementCoins;
            _coins.SetImmediate(Game.Currency.Balance - gained);
            _heading.text = _result.IsDaily ? "DAILY CLEARED!" : _result.IsWeekly ? "EVENT LEVEL CLEARED!"
                          : _result.Tag == Snake.LevelTag.Boss ? "BOSS DEFEATED!"
                          : _result.Tag == Snake.LevelTag.SuperExtreme ? "LEGENDARY!"
                          : _result.Tag != Snake.LevelTag.None ? Snake.LevelTags.Name(_result.Tag).ToUpperInvariant() + " CLEARED!"
                          : "LEVEL CLEARED!";
            _sub.text = _result.IsDaily || _result.IsWeekly ? $"You revealed: {_result.PictureName}" : $"Level {_result.Level}  •  You revealed: {_result.PictureName}";
            _rewardText.text = BuildRewardLines();
            _extra.text = "";
            _x3Done = false;
            if (_result.NewAchievements != null && _result.NewAchievements.Length > 0)
                _extra.text = "Achievement: " + string.Join(", ", _result.NewAchievements);
            else if (!_result.IsDaily && _result.Completion.CompletedWorld)
                _extra.text = "World complete! Next world unlocked.";

            bool special = _result.IsDaily || _result.IsWeekly;
            bool worldEnd = !special && (_result.Completion.CompletedWorld || !_result.HasNextLevel);
            _next.SetText(_result.IsWeekly && !Game.Weekly.AllCleared ? "NEXT EVENT LEVEL" : special ? "CONTINUE" : worldEnd ? "CONTINUE" : "NEXT LEVEL");
            _retry.gameObject.SetActive(!special);

            foreach (Image s in _stars)
            {
                s.sprite = TextureFactory.StarEmptySprite;
                s.transform.localScale = Vector3.one;
            }
            SetButtonsVisible(false);
            if (_sequence != null) StopCoroutine(_sequence);
            _sequence = StartCoroutine(Sequence(gained));
        }

        private string BuildRewardLines()
        {
            if (_result.IsDaily)
            {
                DailyChallengeResultLines(out string lines);
                return lines;
            }
            if (_result.IsWeekly)
            {
                var w = new System.Text.StringBuilder();
                if (_result.WeeklyCoins > 0) w.Append($"Event reward  +{_result.WeeklyCoins}\n");
                if (_result.WeeklyGems > 0) w.Append($"All 5 cleared! Gems  +{_result.WeeklyGems}\n");
                if (_result.AchievementCoins > 0) w.Append($"Achievements  +{_result.AchievementCoins}\n");
                if (w.Length == 0) w.Append("Already cleared");
                return w.ToString().TrimEnd('\n');
            }
            var r = _result.Reward;
            var sb = new System.Text.StringBuilder();
            if (_result.Tag != Snake.LevelTag.None && r.BaseCoins > 0) sb.Append($"{Snake.LevelTags.Name(_result.Tag)}: {Snake.LevelTags.CoinMultiplier(_result.Tag)}x coins!\n");
            if (r.BaseCoins > 0) sb.Append($"Level reward  +{r.BaseCoins}\n");
            if (r.TwoStarCoins > 0) sb.Append($"2-star bonus  +{r.TwoStarCoins}\n");
            if (r.ThreeStarCoins > 0) sb.Append($"3-star bonus  +{r.ThreeStarCoins}\n");
            if (r.WorldCoins > 0) sb.Append($"World complete  +{r.WorldCoins}\n");
            if (_result.AchievementCoins > 0) sb.Append($"Achievements  +{_result.AchievementCoins}\n");
            if (_result.Gems + _result.AchievementGems > 0) sb.Append($"Gems  +{_result.Gems + _result.AchievementGems}\n");
            if (_result.WinStreak >= 2) sb.Append($"{_result.WinStreak} wins in a row: free booster next level!\n");
            if (sb.Length == 0) sb.Append(_result.Stars < 3 ? "Keep more hearts for more stars!" : "Rewards already collected");
            return sb.ToString().TrimEnd('\n');
        }

        private void DailyChallengeResultLines(out string lines)
        {
            var d = _result.Daily;
            if (d.Coins <= 0) { lines = "Daily reward already collected today"; return; }
            var sb = new System.Text.StringBuilder();
            sb.Append($"Daily reward  +{d.Coins - d.StreakBonusCoins}\n");
            if (d.StreakBonusCoins > 0) sb.Append($"{d.Streak} day streak bonus  +{d.StreakBonusCoins}\n");
            if (d.Gems > 0) sb.Append($"Gems  +{d.Gems}\n");
            if (d.FreezesUsed > 0) sb.Append($"Streak Freeze used ({d.FreezesUsed})\n");
            lines = sb.ToString().TrimEnd('\n');
        }

        private void SetButtonsVisible(bool on)
        {
            _next.gameObject.SetActive(on);
            _map.gameObject.SetActive(on);
            _share.gameObject.SetActive(on);
            _x3.gameObject.SetActive(on && !_x3Done && !_result.IsDaily && !_result.IsWeekly && _result.Reward.Total > 0 && Game.Ads.RewardedButtonsVisible);
            if (!_result.IsDaily && !_result.IsWeekly) _retry.gameObject.SetActive(on);
        }

        private IEnumerator Sequence(long gained)
        {
            yield return new WaitForSecondsRealtime(0.35f);
            int stars = _result.IsDaily ? 3 : _result.Stars;
            for (int i = 0; i < 3; i++)
            {
                if (i >= stars) break;
                Image s = _stars[i];
                s.sprite = TextureFactory.StarSprite;
                Game.Audio.Play(Sfx.Star, 1f, 1f + i * 0.12f);
                Haptics.Light();
                if (i == 0) UIConfetti.Burst(Root, new Vector2(0f, 120f), 40);
                yield return Tween.Run(0.28f, Ease.OutBack, k => s.transform.localScale = Vector3.one * Mathf.LerpUnclamped(2f, 1f, k));
                yield return new WaitForSecondsRealtime(0.08f);
            }
            if (stars >= 3) { UIConfetti.Burst(Root, new Vector2(0f, 120f), 70); Haptics.Success(); }
            else Haptics.Medium();
            if (gained > 0)
            {
                Vector2 from = RectTransformUtility.WorldToScreenPoint(null, _panel.position);
                bool done = false;
                UI.FlyCoins(from, _coins, Mathf.Clamp((int)(gained / 10), 3, 12), () => Game.Audio.Play(Sfx.Coin, 0.6f), () => done = true);
                _coins.SetTarget(Game.Currency.Balance);
                float timeout = 2.5f;
                while (!done && timeout > 0f) { timeout -= Time.unscaledDeltaTime; yield return null; }
            }
            SetButtonsVisible(true);
            _sequence = null;
        }

        protected override void Update()
        {
            base.Update();
            if (_rays != null) _rays.rectTransform.Rotate(0f, 0f, 12f * Time.unscaledDeltaTime);
        }

        public override bool OnBack()
        {
            Game.QuitToMap();
            return true;
        }
    }
}
