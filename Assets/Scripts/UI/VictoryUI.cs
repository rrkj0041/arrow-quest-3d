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
        private UIButton _next, _retry, _map;
        private Coroutine _sequence;

        protected override void Build()
        {
            Image dim = UIFactory.Image(Root, "Dim", null, new Color(0.02f, 0.06f, 0.18f, 0.45f));
            UIFactory.Stretch(dim.rectTransform, -400, -400, -400, -400);
            dim.raycastTarget = true;
            _coins = UIFactory.CoinPill(Root, new Vector2(1f, 1f), new Vector2(-36f, -48f));

            _rays = UIFactory.Image(Root, "Rays", TextureFactory.Rays, new Color(1f, 0.95f, 0.6f, 0.35f));
            UIFactory.Place(_rays.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 330f), new Vector2(1300f, 1300f));

            _panel = UIFactory.Panel(Root, new Vector2(900f, 1080f), UITheme.PanelTop, UITheme.PanelBottom);
            UIFactory.Place(_panel, new Vector2(0.5f, 0.5f), new Vector2(0f, -60f), new Vector2(900f, 1080f));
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
            UIFactory.Place(_rewardText.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -560f), new Vector2(800f, 180f));
            _extra = UIFactory.Text(_panel, "", UITheme.FontSmall, UITheme.Gold);
            UIFactory.Place(_extra.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -680f), new Vector2(800f, 60f));

            _next = UIFactory.Button(_panel, "NEXT", UITheme.Green, new Vector2(640f, 160f), () => Game.NextLevel(), "play", 64f);
            UIFactory.Place(_next.Rect, new Vector2(0.5f, 0f), new Vector2(0f, 230f), new Vector2(640f, 160f));
            _retry = UIFactory.RoundButton(_panel, "restart", UITheme.Purple, 120f, () => Game.RetryLevel());
            UIFactory.Place(_retry.Rect, new Vector2(0.5f, 0f), new Vector2(-120f, 85f), new Vector2(120f, 120f));
            _map = UIFactory.RoundButton(_panel, "map", UITheme.Blue, 120f, () => Game.QuitToMap());
            UIFactory.Place(_map.Rect, new Vector2(0.5f, 0f), new Vector2(120f, 85f), new Vector2(120f, 120f));
        }

        public void Present(LevelResult result) => _result = result;

        protected override void OnShow()
        {
            long gained = _result.IsDaily ? _result.DailyCoins + _result.AchievementCoins : _result.Reward.Total + _result.AchievementCoins;
            _coins.SetImmediate(Game.Currency.Balance - gained);
            _heading.text = _result.IsDaily ? "DAILY CLEARED!" : "LEVEL CLEARED!";
            _sub.text = _result.IsDaily ? $"You revealed: {_result.PictureName}" : $"Level {_result.Level}  •  You revealed: {_result.PictureName}";
            _rewardText.text = BuildRewardLines();
            _extra.text = "";
            if (_result.NewAchievements != null && _result.NewAchievements.Length > 0)
                _extra.text = "Achievement: " + string.Join(", ", _result.NewAchievements);
            else if (!_result.IsDaily && _result.Completion.CompletedWorld)
                _extra.text = "World complete! Next world unlocked.";

            bool worldEnd = !_result.IsDaily && (_result.Completion.CompletedWorld || !_result.HasNextLevel);
            _next.SetText(_result.IsDaily ? "CONTINUE" : worldEnd ? "CONTINUE" : "NEXT LEVEL");
            _retry.gameObject.SetActive(!_result.IsDaily);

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
                return _result.DailyCoins > 0 ? $"Daily reward  +{_result.DailyCoins}" : "Daily reward already collected today";
            var r = _result.Reward;
            var sb = new System.Text.StringBuilder();
            if (r.BaseCoins > 0) sb.Append($"Level reward  +{r.BaseCoins}\n");
            if (r.TwoStarCoins > 0) sb.Append($"2-star bonus  +{r.TwoStarCoins}\n");
            if (r.ThreeStarCoins > 0) sb.Append($"3-star bonus  +{r.ThreeStarCoins}\n");
            if (r.WorldCoins > 0) sb.Append($"World complete  +{r.WorldCoins}\n");
            if (_result.AchievementCoins > 0) sb.Append($"Achievements  +{_result.AchievementCoins}\n");
            if (_result.Gems > 0) sb.Append($"Gems  +{_result.Gems}\n");
            if (sb.Length == 0) sb.Append(_result.Stars < 3 ? "Keep more hearts for more stars!" : "Rewards already collected");
            return sb.ToString().TrimEnd('\n');
        }

        private void SetButtonsVisible(bool on)
        {
            _next.gameObject.SetActive(on);
            _map.gameObject.SetActive(on);
            if (!_result.IsDaily) _retry.gameObject.SetActive(on);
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
                yield return Tween.Run(0.28f, Ease.OutBack, k => s.transform.localScale = Vector3.one * Mathf.LerpUnclamped(2f, 1f, k));
                yield return new WaitForSecondsRealtime(0.08f);
            }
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
