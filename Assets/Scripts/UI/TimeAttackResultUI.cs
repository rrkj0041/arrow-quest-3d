using ArrowQuest.Audio;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ArrowQuest.UI
{
    /// <summary>End of a Time Attack run: score, best, boards, coins and gems, share, play again.</summary>
    public sealed class TimeAttackResultUI : UIScreen
    {
        private TextMeshProUGUI _score, _best, _lines, _head;
        private UIButton _again;
        private int _stop, _stopStars;
        private CoinCounter _coins;
        private int _scoreValue;
        private float _shownAt;

        protected override void Build()
        {
            Image dim = UIFactory.Image(Root, "Dim", null, UITheme.Dim);
            UIFactory.Stretch(dim.rectTransform, -400, -400, -400, -400);
            dim.raycastTarget = true;
            _coins = UIFactory.CoinPill(Root, new Vector2(1f, 1f), new Vector2(-36f, -48f));

            RectTransform panel = UIFactory.Panel(Root, new Vector2(880f, 1200f), UITheme.PanelTop, UITheme.PanelBottom);
            UIFactory.Place(panel, new Vector2(0.5f, 0.5f), new Vector2(0f, -40f), new Vector2(880f, 1200f));
            PopTarget = panel;

            Image ribbon = UIFactory.Image(panel, "Ribbon", Visuals.TextureFactory.RoundedRect, Color.white, true);
            UIFactory.Place(ribbon.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, 10f), new Vector2(760f, 150f));
            ribbon.gameObject.AddComponent<UIGradient>().Set(UITheme.Lighten(UITheme.Red, 0.25f), UITheme.Darken(UITheme.Red, 0.8f));
            _head = UIFactory.Heading(ribbon.rectTransform, "TIME'S UP!", UITheme.FontTitle, Color.white);
            UIFactory.Stretch(_head.rectTransform, 20, 20, 10, 20);

            Image bolt = UIFactory.Image(panel, "Bolt", Visuals.TextureFactory.Icon("bolt"), UITheme.Yellow);
            UIFactory.Place(bolt.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -190f), new Vector2(110f, 110f));
            _score = UIFactory.Heading(panel, "0", 170f, Color.white);
            UIFactory.Place(_score.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -330f), new Vector2(800f, 190f));
            TextMeshProUGUI pts = UIFactory.Text(panel, "POINTS", UITheme.FontSmall, UITheme.TextSoft);
            UIFactory.Place(pts.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -435f), new Vector2(400f, 50f));
            _best = UIFactory.Heading(panel, "", UITheme.FontBody, UITheme.Gold);
            UIFactory.Place(_best.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -500f), new Vector2(800f, 70f));

            Image box = UIFactory.Image(panel, "Stats", Visuals.TextureFactory.RoundedRect, UITheme.PanelDark, true);
            UIFactory.Place(box.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -640f), new Vector2(740f, 190f));
            _lines = UIFactory.Text(box.rectTransform, "", UITheme.FontBody, Color.white, TextAlignmentOptions.Center, true);
            UIFactory.Stretch(_lines.rectTransform, 20, 20, 14, 14);

            _again = UIFactory.Button(panel, "PLAY AGAIN", UITheme.Green, new Vector2(640f, 150f), OnAgain, "restart", 54f);
            UIFactory.Place(_again.Rect, new Vector2(0.5f, 0f), new Vector2(0f, 370f), new Vector2(640f, 150f));
            UIButton share = UIFactory.Button(panel, "SHARE", UITheme.Cyan, new Vector2(640f, 120f), () => Game.ShareResult(), "globe", 46f);
            UIFactory.Place(share.Rect, new Vector2(0.5f, 0f), new Vector2(0f, 220f), new Vector2(640f, 120f));
            UIButton menu = UIFactory.Button(panel, "MENU", UITheme.Blue, new Vector2(640f, 110f), () => { if (_stop > 0) Game.OpenTimeAttackPath(); else Game.OpenMainMenu(); }, "home", UITheme.FontBody);
            UIFactory.Place(menu.Rect, new Vector2(0.5f, 0f), new Vector2(0f, 85f), new Vector2(640f, 110f));
        }

        private void OnAgain()
        {
            if (_stop > 0) Game.StartTimeAttackStop(_stopStars > 0 ? _stop + 1 : _stop);
            else Game.StartTimeAttack();
        }

        /// <summary>Result of a path stop: pass or fail, boards against the target, stars. Call right after <see cref="Present"/>.</summary>
        public void SetStop(int stop, int stars, int target, int boards, int chestUnlocked)
        {
            _stop = stop; _stopStars = stars;
            _head.text = stars > 0 ? "STOP " + stop + " PASSED!" : "TIME'S UP!";
            _again.SetText(stars > 0 ? "NEXT STOP" : "TRY AGAIN");
            string star = new string('*', stars) + new string('-', 3 - stars);
            string extra = stars > 0 ? $"Stars  {star}\n" : "";
            string chest = chestUnlocked > 0 ? "Chest unlocked on the path!\n" : "";
            _lines.text = $"Boards  {boards} of {target} needed\n" + extra + chest + _lines.text.Replace($"Boards cleared  {boards}\n", "").Replace($"Boards cleared  {boards}", "");
            _lines.text = _lines.text.TrimEnd('\n');
        }

        public void Present(int score, int previousBest, bool newBest, int boards, int coins, int gems, string[] achievements)
        {
            _scoreValue = score;
            _stop = 0; _stopStars = 0;
            _head.text = "TIME'S UP!";
            _again.SetText("PLAY AGAIN");
            _best.text = newBest ? "NEW BEST SCORE!" : "Best: " + previousBest;
            var sb = new System.Text.StringBuilder();
            sb.Append($"Boards cleared  {boards}\n");
            if (coins > 0) sb.Append($"Coins  +{coins}\n");
            if (gems > 0) sb.Append($"Gems  +{gems}\n");
            if (achievements != null && achievements.Length > 0) sb.Append("Achievement: " + string.Join(", ", achievements));
            _lines.text = sb.ToString().TrimEnd('\n');
        }

        protected override void OnShow()
        {
            _coins.SetImmediate(Game.Currency.Balance);
            _shownAt = Time.unscaledTime;
            _score.text = "0";
            Game.Audio.Play(Sfx.Coin);
        }

        protected override void Update()
        {
            base.Update();
            if (_score == null || !IsVisible) return;
            float k = Mathf.Clamp01((Time.unscaledTime - _shownAt) / 1.2f);
            _score.text = Mathf.RoundToInt(_scoreValue * (1f - (1f - k) * (1f - k))).ToString();
        }

        public override bool OnBack()
        {
            Game.OpenMainMenu();
            return true;
        }
    }
}
