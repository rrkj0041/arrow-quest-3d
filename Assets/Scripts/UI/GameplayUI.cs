using ArrowQuest.Core;
using ArrowQuest.Progression;
using ArrowQuest.Puzzle;
using ArrowQuest.Visuals;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ArrowQuest.UI
{
    /// <summary>
    /// In-level HUD. Top: pause, level title, progress bar, coins. Bottom: undo, restart, hint
    /// (with price badge) and the move counter. No full-screen raycast blockers, so taps reach the board.
    /// </summary>
    public sealed class GameplayUI : UIScreen
    {
        private TextMeshProUGUI _title;
        private TextMeshProUGUI _subtitle;
        private RectTransform _progressFill;
        private TextMeshProUGUI _moves;
        private TextMeshProUGUI _movesCaption;
        private CoinCounter _coins;
        private UIButton _pause, _undo, _restart, _hint;
        private bool _tutorialLock;
        private float _progressShown;

        public CoinCounter Coins => _coins;

        protected override void Build()
        {
            // Soft shades behind the HUD so white text stays readable on snow (no raycasts).
            Image topShade = UIFactory.Image(Root, "TopShade", null, Color.white);
            RectTransform ts = topShade.rectTransform;
            ts.anchorMin = new Vector2(0f, 1f); ts.anchorMax = new Vector2(1f, 1f); ts.pivot = new Vector2(0.5f, 1f);
            ts.offsetMin = new Vector2(-200f, -330f); ts.offsetMax = new Vector2(200f, 200f);
            topShade.gameObject.AddComponent<UIGradient>().Set(new Color(0.03f, 0.12f, 0.35f, 0.7f), new Color(0.03f, 0.12f, 0.35f, 0f));
            Image bottomShade = UIFactory.Image(Root, "BottomShade", null, Color.white);
            RectTransform bs = bottomShade.rectTransform;
            bs.anchorMin = Vector2.zero; bs.anchorMax = new Vector2(1f, 0f); bs.pivot = new Vector2(0.5f, 0f);
            bs.offsetMin = new Vector2(-200f, -200f); bs.offsetMax = new Vector2(200f, 300f);
            bottomShade.gameObject.AddComponent<UIGradient>().Set(new Color(0.03f, 0.12f, 0.35f, 0f), new Color(0.03f, 0.12f, 0.35f, 0.6f));

            // Top bar.
            _pause = UIFactory.RoundButton(Root, "pause", UITheme.Blue, 120f, () => { if (!_tutorialLock) Game.Pause(); });
            UIFactory.Place(_pause.Rect, new Vector2(0f, 1f), new Vector2(100f, -96f), new Vector2(120f, 120f));
            _coins = UIFactory.CoinPill(Root, new Vector2(1f, 1f), new Vector2(-36f, -48f));

            // Dark plate so the title reads on every environment (bright sky islands, snow, sand).
            Image titlePlate = UIFactory.Image(Root, "TitlePlate", TextureFactory.RoundedRect, UITheme.PanelDark, true);
            UIFactory.Place(titlePlate.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -110f), new Vector2(620f, 150f));
            titlePlate.raycastTarget = false;
            _title = UIFactory.Heading(Root, "LEVEL 1", UITheme.FontTitle, Color.white);
            UIFactory.Place(_title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -80f), new Vector2(560f, 100f));
            _subtitle = UIFactory.Text(Root, "", UITheme.FontSmall, UITheme.TextSoft);
            _subtitle.outlineWidth = 0.2f;
            _subtitle.outlineColor = UITheme.Outline;
            UIFactory.Place(_subtitle.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -146f), new Vector2(700f, 50f));

            RectTransform bar = UIFactory.Rect("Progress", Root);
            UIFactory.Place(bar, new Vector2(0.5f, 1f), new Vector2(0f, -200f), new Vector2(560f, 34f));
            Image barBg = UIFactory.Image(bar, "Bg", TextureFactory.RoundedRect, UITheme.PanelDark, true);
            UIFactory.Stretch(barBg.rectTransform);
            Image fill = UIFactory.Image(bar, "Fill", TextureFactory.RoundedRect, Color.white, true);
            fill.gameObject.AddComponent<UIGradient>().Set(UITheme.Lighten(UITheme.Cyan, 0.3f), UITheme.Cyan);
            _progressFill = fill.rectTransform;
            _progressFill.anchorMin = Vector2.zero;
            _progressFill.anchorMax = new Vector2(0f, 1f);
            _progressFill.pivot = new Vector2(0f, 0.5f);
            _progressFill.offsetMin = new Vector2(5f, 5f);
            _progressFill.offsetMax = new Vector2(5f, -5f);

            // Bottom bar.
            RectTransform movesPill = UIFactory.Rect("Moves", Root);
            UIFactory.Place(movesPill, new Vector2(0.5f, 0f), new Vector2(0f, 300f), new Vector2(330f, 110f));
            Image mbg = UIFactory.Image(movesPill, "Bg", TextureFactory.RoundedRect, UITheme.PanelDark, true);
            UIFactory.Stretch(mbg.rectTransform);
            _movesCaption = UIFactory.Text(movesPill, "MOVES", 26f, UITheme.TextSoft);
            UIFactory.Place(_movesCaption.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -22f), new Vector2(300f, 34f));
            _moves = UIFactory.Text(movesPill, "0", UITheme.FontLarge, Color.white);
            UIFactory.Place(_moves.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 38f), new Vector2(300f, 70f));

            float y = 130f;
            _undo = UIFactory.RoundButton(Root, "undo", UITheme.Orange, 150f, () => { if (!_tutorialLock) Game.Undo(); }, "Undo");
            UIFactory.Place(_undo.Rect, new Vector2(0.2f, 0f), new Vector2(0f, y), new Vector2(150f, 150f));
            _restart = UIFactory.RoundButton(Root, "restart", UITheme.Purple, 150f, () => { if (!_tutorialLock) Game.Restart(); }, "Restart");
            UIFactory.Place(_restart.Rect, new Vector2(0.5f, 0f), new Vector2(0f, y), new Vector2(150f, 150f));
            _hint = UIFactory.RoundButton(Root, "hint", UITheme.Green, 150f, () => { if (!_tutorialLock) Game.UseHint(); }, "Hint");
            UIFactory.Place(_hint.Rect, new Vector2(0.8f, 0f), new Vector2(0f, y), new Vector2(150f, 150f));
        }

        protected override void OnShow()
        {
            _coins.SetImmediate(Game.Currency.Balance);
            Game.CoinsChanged -= OnCoins;
            Game.CoinsChanged += OnCoins;
            _progressShown = 0f;
            Refresh();
        }

        protected override void OnHide() => Game.CoinsChanged -= OnCoins;

        private void OnCoins(long v) => _coins.SetTarget(v);

        /// <summary>Re-reads the session (called on every board change).</summary>
        public void Refresh()
        {
            PuzzleSession s = Game.Puzzle != null ? Game.Puzzle.Session : null;
            if (s == null || _title == null) return;
            if (Game.IsDailyChallenge)
            {
                _title.text = "DAILY";
                _subtitle.text = "Daily Challenge";
            }
            else
            {
                _title.text = "LEVEL " + s.Level.Number;
                string area = Game.AreaTheme(LevelCatalog.AreaOf(s.Level.Number)).Title;
                _subtitle.text = $"{area}  •  {s.Level.Tier}";
            }
            if (s.MoveLimit > 0)
            {
                _movesCaption.text = "MOVES LEFT";
                _moves.text = s.MovesLeft.ToString();
                _moves.color = s.MovesLeft <= 3 ? UITheme.Red : Color.white;
            }
            else
            {
                _movesCaption.text = "MOVES";
                _moves.text = s.Moves.ToString();
                _moves.color = Color.white;
            }
            int cost = Game.HintCost;
            _hint.SetBadge(cost > 0 ? cost.ToString() : "FREE");
            _undo.SetInteractable(s.CanUndo && !_tutorialLock);
            _restart.SetInteractable(!_tutorialLock);
            _hint.SetInteractable(!_tutorialLock && s.Status == SessionStatus.Playing);
            _pause.SetInteractable(!_tutorialLock);
        }

        /// <summary>Tutorial disables the side buttons until free play.</summary>
        public void SetTutorialLock(bool locked)
        {
            _tutorialLock = locked;
            Refresh();
        }

        protected override void Update()
        {
            base.Update();
            PuzzleSession s = Game != null && Game.Puzzle != null ? Game.Puzzle.Session : null;
            float target = s != null ? s.Progress : 0f;
            _progressShown = Mathf.MoveTowards(_progressShown, target, Time.unscaledDeltaTime * 1.8f);
            _progressFill.sizeDelta = new Vector2(Mathf.Max(24f, 550f * _progressShown), _progressFill.sizeDelta.y);
        }

        public override bool OnBack()
        {
            if (_tutorialLock) return true;
            Game.Pause();
            return true;
        }
    }
}
