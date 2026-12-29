using ArrowQuest.Economy;
using ArrowQuest.Progression;
using ArrowQuest.Snake;
using ArrowQuest.Visuals;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ArrowQuest.UI
{
    /// <summary>
    /// In-level HUD. Top: pause, shop, level title, hearts, progress, coins and gems.
    /// Bottom: restart and the three power-ups (Hint, Auto, Eraser) with their counts.
    /// No full-screen raycast blockers, so taps reach the board.
    /// </summary>
    public sealed class GameplayUI : UIScreen
    {
        private TextMeshProUGUI _title, _subtitle, _gems, _arrowsLeft;
        private RectTransform _progressFill;
        private CoinCounter _coins;
        private RectTransform _heartRow;
        private readonly System.Collections.Generic.List<Image> _hearts = new System.Collections.Generic.List<Image>();
        private UIButton _pause, _shop, _restart, _hint, _auto, _eraser, _wand, _rotate, _buyBack;
        private RectTransform _progressBar, _tagPill;
        private Image _tagBg, _arrowsLeftBg;
        private TextMeshProUGUI _tagText, _timer, _streak;
        private float _buyBackUntil;
        private bool _tutorialLock;
        private float _progressShown;
        private int _lastHearts = -1;

        public CoinCounter Coins => _coins;

        protected override void Build()
        {
            Image topShade = UIFactory.Image(Root, "TopShade", null, Color.white);
            RectTransform ts = topShade.rectTransform;
            ts.anchorMin = new Vector2(0f, 1f); ts.anchorMax = new Vector2(1f, 1f); ts.pivot = new Vector2(0.5f, 1f);
            ts.offsetMin = new Vector2(-200f, -360f); ts.offsetMax = new Vector2(200f, 200f);
            topShade.gameObject.AddComponent<UIGradient>().Set(new Color(0.03f, 0.12f, 0.35f, 0.7f), new Color(0.03f, 0.12f, 0.35f, 0f));
            topShade.raycastTarget = false;
            Image bottomShade = UIFactory.Image(Root, "BottomShade", null, Color.white);
            RectTransform bs = bottomShade.rectTransform;
            bs.anchorMin = Vector2.zero; bs.anchorMax = new Vector2(1f, 0f); bs.pivot = new Vector2(0.5f, 0f);
            bs.offsetMin = new Vector2(-200f, -200f); bs.offsetMax = new Vector2(200f, 300f);
            bottomShade.gameObject.AddComponent<UIGradient>().Set(new Color(0.03f, 0.12f, 0.35f, 0f), new Color(0.03f, 0.12f, 0.35f, 0.6f));
            bottomShade.raycastTarget = false;

            bool S = SampleLook.Simple;
            _pause = UIFactory.RoundButton(Root, "pause", S ? UITheme.Green : UITheme.Blue, 120f, () => { if (!_tutorialLock) Game.Pause(); });
            _shop = UIFactory.RoundButton(Root, "shop", UITheme.Orange, 110f, () => { if (!_tutorialLock) Game.OpenShop(); });
            if (S)
            {
                UIFactory.Place(_pause.Rect, new Vector2(1f, 1f), new Vector2(-70f, -84f), new Vector2(110f, 110f));
                UIFactory.Place(_shop.Rect, new Vector2(1f, 1f), new Vector2(-196f, -84f), new Vector2(110f, 110f));
            }
            else
            {
                UIFactory.Place(_pause.Rect, new Vector2(0f, 1f), new Vector2(100f, -96f), new Vector2(120f, 120f));
                UIFactory.Place(_shop.Rect, new Vector2(0f, 1f), new Vector2(100f, -236f), new Vector2(110f, 110f));
            }

            _coins = S ? UIFactory.CoinPill(Root, new Vector2(0f, 1f), new Vector2(30f, -34f)) : UIFactory.CoinPill(Root, new Vector2(1f, 1f), new Vector2(-36f, -48f));
            _gems = GemPill(Root, new Vector2(-36f, -156f));

            Image titlePlate = UIFactory.Image(Root, "TitlePlate", TextureFactory.RoundedRect, UITheme.PanelDark, true);
            UIFactory.Place(titlePlate.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -110f), new Vector2(400f, 150f)); // fits between the pause button and the coin pill on 9:16
            titlePlate.raycastTarget = false;
            UIFactory.Gloss(titlePlate);
            _title = UIFactory.Heading(Root, "LEVEL 1", UITheme.FontTitle, UITheme.PlateText);
            UIFactory.Place(_title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -80f), new Vector2(370f, 100f));
            _subtitle = UIFactory.Text(Root, "", UITheme.FontSmall, UITheme.PlateText);
            _subtitle.outlineWidth = 0.2f;
            _subtitle.outlineColor = UITheme.Outline;
            UIFactory.Place(_subtitle.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -146f), new Vector2(370f, 50f));

            if (S)
            {
                Image hp = UIFactory.Image(Root, "HeartPill", TextureFactory.RoundedRect, UITheme.PanelDark, true);
                UIFactory.Place(hp.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -86f), new Vector2(300f, 88f));
                hp.raycastTarget = false;
                UIFactory.Gloss(hp);
            }
            _heartRow = UIFactory.Rect("Hearts", Root);
            if (S) UIFactory.Place(_heartRow, new Vector2(0.5f, 1f), new Vector2(0f, -86f), new Vector2(280f, 80f));
            else UIFactory.Place(_heartRow, new Vector2(0.5f, 1f), new Vector2(0f, -232f), new Vector2(500f, 80f));

            RectTransform bar = UIFactory.Rect("Progress", Root);
            _progressBar = bar;
            UIFactory.Place(bar, new Vector2(0.5f, 1f), new Vector2(0f, -296f), new Vector2(480f, 30f));
            Image barBg = UIFactory.Image(bar, "Bg", TextureFactory.RoundedRect, UITheme.PanelDark, true);
            UIFactory.Stretch(barBg.rectTransform);
            UIFactory.Gloss(barBg);
            Image fill = UIFactory.Image(bar, "Fill", TextureFactory.RoundedRect, Color.white, true);
            fill.gameObject.AddComponent<UIGradient>().Set(UITheme.Lighten(UITheme.Cyan, 0.3f), UITheme.Cyan);
            _progressFill = fill.rectTransform;
            _progressFill.anchorMin = Vector2.zero;
            _progressFill.anchorMax = new Vector2(0f, 1f);
            _progressFill.pivot = new Vector2(0f, 0.5f);
            _progressFill.offsetMin = new Vector2(5f, 5f);
            _progressFill.offsetMax = new Vector2(5f, -5f);
            // Dark pill behind the counter so it stays readable on white snow worlds.
            Image leftBg = UIFactory.Image(Root, "ArrowsLeftBg", TextureFactory.RoundedRect, UITheme.PanelDark, true);
            _arrowsLeftBg = leftBg;
            UIFactory.Place(leftBg.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -340f), new Vector2(280f, 48f));
            leftBg.raycastTarget = false;
            UIFactory.Gloss(leftBg);
            _arrowsLeft = UIFactory.Text(Root, "", 30f, UITheme.PlateText);
            _arrowsLeft.outlineWidth = 0.2f;
            _arrowsLeft.outlineColor = UITheme.Outline;
            UIFactory.Place(_arrowsLeft.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -340f), new Vector2(260f, 44f));

            // Bottom row: restart and five boosters.
            const float y = 128f, d = 124f;
            float[] xs = { 0.09f, 0.254f, 0.418f, 0.582f, 0.746f, 0.91f };
            _restart = UIFactory.RoundButton(Root, "restart", UITheme.Purple, d, () => { if (!_tutorialLock) Game.Restart(); }, "Restart");
            UIFactory.Place(_restart.Rect, new Vector2(xs[0], 0f), new Vector2(0f, y), new Vector2(d, d));
            _hint = UIFactory.RoundButton(Root, "hint", UITheme.Green, d, () => { if (!_tutorialLock) Game.UsePowerUp(PowerUp.Hint); }, "Hint");
            UIFactory.Place(_hint.Rect, new Vector2(xs[1], 0f), new Vector2(0f, y), new Vector2(d, d));
            _auto = UIFactory.RoundButton(Root, "bolt", UITheme.Blue, d, () => { if (!_tutorialLock) Game.UsePowerUp(PowerUp.Auto); }, "Auto");
            UIFactory.Place(_auto.Rect, new Vector2(xs[2], 0f), new Vector2(0f, y), new Vector2(d, d));
            _eraser = UIFactory.RoundButton(Root, "eraser", UITheme.Red, d, () => { if (!_tutorialLock) Game.UsePowerUp(PowerUp.Eraser); }, "Eraser");
            UIFactory.Place(_eraser.Rect, new Vector2(xs[3], 0f), new Vector2(0f, y), new Vector2(d, d));
            _wand = UIFactory.RoundButton(Root, "star", UITheme.Pink, d, () => { if (!_tutorialLock) Game.UsePowerUp(PowerUp.Wand); }, "Wand");
            UIFactory.Place(_wand.Rect, new Vector2(xs[4], 0f), new Vector2(0f, y), new Vector2(d, d));
            _rotate = UIFactory.RoundButton(Root, "undo", UITheme.Cyan, d, () => { if (!_tutorialLock) Game.UsePowerUp(PowerUp.Rotate); }, "Rotate");
            UIFactory.Place(_rotate.Rect, new Vector2(xs[5], 0f), new Vector2(0f, y), new Vector2(d, d));

            if (S)
            {
                // Simple HUD: boosters become three cream stones (Hint, Auto, Eraser); the rest is tucked away.
                float[] sx = { 0.16f, 0.385f, 0.61f, 0.835f };
                UIButton[] three = { _hint, _auto, _eraser, _wand };
                Color[] ic = { new Color(1f, 0.66f, 0.05f), new Color(0.15f, 0.48f, 1f), new Color(0.95f, 0.30f, 0.42f), new Color(0.62f, 0.32f, 0.95f) };
                for (int i = 0; i < 4; i++)
                {
                    UIFactory.Place(three[i].Rect, new Vector2(sx[i], 0f), new Vector2(0f, 150f), new Vector2(172f, 172f));
                    three[i].Background.sprite = TextureFactory.ButtonShape;
                    three[i].Background.type = Image.Type.Sliced;
                    var gr = three[i].Background.GetComponent<UIGradient>();
                    if (gr != null) gr.Set(Color.white, new Color(0.74f, 0.87f, 1f));
                    string[] iconNames = { "icon_hint", "icon_auto", "icon_eraser", "icon_whoosh" };
                    Texture2D itex = Resources.Load<Texture2D>("ArrowQuest/" + iconNames[i]);
                    if (itex != null)
                    {
                        three[i].Icon.sprite = Sprite.Create(itex, new Rect(0, 0, itex.width, itex.height), new Vector2(0.5f, 0.5f), 100f);
                        three[i].Icon.color = Color.white;
                        three[i].Icon.preserveAspect = true;
                    }
                    else three[i].Icon.color = ic[i];
                    UIFactory.Place(three[i].Icon.rectTransform, new Vector2(0.5f, 0.62f), Vector2.zero, new Vector2(118f, 118f));
                    if (three[i].Label != null) { three[i].Label.color = Color.white; }
                }
                if (_wand.Label != null) _wand.Label.text = ShopManager.WhooshName;
                titlePlate.gameObject.SetActive(false);
                Transform tpb = Root.Find("TitlePlateBorder"); if (tpb != null) tpb.gameObject.SetActive(false);
                _title.fontSize = 44f; _title.color = Color.white;
                UIFactory.Place(_title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -176f), new Vector2(420f, 60f));
            }

            // Special-level badge (Hard, Boss, ...), under the gem pill.
            _tagPill = UIFactory.Rect("TagPill", Root);
            UIFactory.Place(_tagPill, new Vector2(1f, 1f), new Vector2(-36f, -258f), new Vector2(240f, 64f), new Vector2(1f, 1f));
            _tagBg = UIFactory.Image(_tagPill, "Bg", TextureFactory.RoundedRect, Color.white, true);
            UIFactory.Stretch(_tagBg.rectTransform);
            _tagText = UIFactory.Text(_tagPill, "", 30f, Color.white);
            UIFactory.Stretch(_tagText.rectTransform, 10, 10, 4, 4);

            // Win streak, under the shop button.
            _streak = UIFactory.Text(Root, "", 28f, UITheme.Gold);
            _streak.outlineWidth = 0.25f;
            _streak.outlineColor = UITheme.Outline;
            UIFactory.Place(_streak.rectTransform, new Vector2(0f, 1f), new Vector2(110f, -320f), new Vector2(200f, 50f));

            // Time Attack clock (replaces the hearts row).
            _timer = UIFactory.Heading(Root, "", 84f, Color.white);
            UIFactory.Place(_timer.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -240f), new Vector2(400f, 100f));

            // Take back the heart lost on a wrong tap (shows for a few seconds after a mistake).
            _buyBack = UIFactory.Button(Root, $"TAKE BACK HEART  {ShopManager.BuyBackPrice}", UITheme.Orange, new Vector2(560f, 96f), () => { Game.BuyBackHeart(); _buyBackUntil = 0f; Refresh(); }, "heart", 34f);
            UIFactory.Place(_buyBack.Rect, new Vector2(0.5f, 1f), new Vector2(0f, -420f), new Vector2(560f, 96f));
            Image coin = UIFactory.Image(_buyBack.Rect, "Coin", TextureFactory.CoinSprite, Color.white);
            UIFactory.Place(coin.rectTransform, new Vector2(1f, 0.5f), new Vector2(-46f, 2f), new Vector2(50f, 50f));
            _buyBack.gameObject.SetActive(false);
        }

        /// <summary>After a wrong tap: offer to buy the heart back for a few seconds.</summary>
        public void OfferBuyBack()
        {
            _buyBackUntil = Time.unscaledTime + 4f;
            Refresh();
        }

        /// <summary>Gem counter pill (same look as the coin pill).</summary>
        public static TextMeshProUGUI GemPill(Transform parent, Vector2 position)
        {
            RectTransform rt = UIFactory.Rect("GemPill", parent);
            UIFactory.Place(rt, new Vector2(1f, 1f), position, new Vector2(220f, 84f), new Vector2(1f, 1f));
            Image bg = UIFactory.Image(rt, "Bg", TextureFactory.RoundedRect, UITheme.PanelDark, true);
            UIFactory.Stretch(bg.rectTransform);
            UIFactory.Gloss(bg);
            Image gem = UIFactory.Image(rt, "Gem", TextureFactory.Icon("gem"), new Color(0.45f, 0.85f, 1f));
            UIFactory.Place(gem.rectTransform, new Vector2(0f, 0.5f), new Vector2(42f, 0f), new Vector2(70f, 70f));
            TextMeshProUGUI label = UIFactory.Text(rt, "0", UITheme.FontBody, UITheme.PlateText, TextAlignmentOptions.Right);
            UIFactory.Stretch(label.rectTransform, 80f, 26f, 4f, 4f);
            return label;
        }

        protected override void OnShow()
        {
            _coins.SetImmediate(Game.Currency.Balance);
            Game.CoinsChanged -= OnCoins;
            Game.CoinsChanged += OnCoins;
            _progressShown = 0f;
            _lastHearts = -1;
            Refresh();
        }

        protected override void OnHide() => Game.CoinsChanged -= OnCoins;

        private void OnCoins(long v) => _coins.SetTarget(v);

        private void BuildHearts(int max)
        {
            foreach (Image h in _hearts) Destroy(h.gameObject);
            _hearts.Clear();
            float size = SampleLook.Simple ? 58f : (max > 6 ? 56f : 70f), gap = 8f;
            float w = max * size + (max - 1) * gap;
            for (int i = 0; i < max; i++)
            {
                Image h = UIFactory.Image(_heartRow, "Heart" + i, TextureFactory.Icon("heart"), UITheme.Red);
                UIFactory.Place(h.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(-w * 0.5f + size * 0.5f + i * (size + gap), 0f), new Vector2(size, size));
                h.raycastTarget = false;
                _hearts.Add(h);
            }
        }

        private void HideForSimple()
        {
            if (!SampleLook.Simple) return;
            foreach (Component c in new Component[] { _restart, _rotate, _arrowsLeft, _subtitle, _progressBar, _arrowsLeftBg })
                if (c != null) c.gameObject.SetActive(false);
            if (_arrowsLeftBg != null) { Transform b = Root.Find("ArrowsLeftBgBorder"); if (b != null) b.gameObject.SetActive(false); }
            foreach (Transform ch in Root) if (ch.name.StartsWith("HeartPill")) ch.gameObject.SetActive(!Game.IsTimeAttack);
            Transform gp = Root.Find("GemPill"); if (gp != null) gp.gameObject.SetActive(false);
            Transform gpb = Root.Find("GemPillBorder"); if (gpb != null) gpb.gameObject.SetActive(false);
            if (Game.IsTimeAttack && Game.TimeAttack != null && Game.TimeAttack.Stop > 0 && _subtitle != null)
            {
                _subtitle.gameObject.SetActive(true);
                _subtitle.fontSize = 32f;
                _subtitle.text = $"Boards {Game.TimeAttack.BoardsCleared} / {Progression.TimeAttackPath.TargetBoards(Game.TimeAttack.Stop)}   |   Score {Game.TimeAttack.Score}";
                UIFactory.Place(_subtitle.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -320f), new Vector2(960f, 50f));
            }
            if (Game.IsDailyChallenge && _subtitle != null)
            {
                int day = Game.DailyChallenge.CompletedToday ? Game.Data.DailyChallengeStreak : Game.DailyChallenge.CurrentStreak + 1;
                _subtitle.gameObject.SetActive(true);
                _subtitle.fontSize = 30f;
                _subtitle.text = $"Today: {Game.DailyChallenge.TodayCoins} coins + {Progression.DailyChallengeManager.GemsForStreak(day)} gems   |   Day {day} streak";
                UIFactory.Place(_subtitle.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -226f), new Vector2(960f, 50f));
            }
        }

        /// <summary>Re-reads the board (called on every board change).</summary>
        public void Refresh()
        {
            RefreshInner();
            HideForSimple();
        }

        private void RefreshInner()
        {
            SnakeBoard b = Game.Puzzle != null ? Game.Puzzle.Board : null;
            if (b == null || _title == null) return;
            bool ta = Game.IsTimeAttack && Game.TimeAttack != null;
            if (Game.IsTimeAttack)
            {
                _title.text = Game.TimeAttack != null && Game.TimeAttack.Stop > 0 ? "STOP " + Game.TimeAttack.Stop : "TIME ATTACK";
                _subtitle.text = "Beat the clock!";
            }
            else if (Game.IsWeekly)
            {
                _title.text = "WEEKLY " + (Game.WeeklyIndex + 1) + "/5";
                _subtitle.text = "Weekly Event";
            }
            else if (Game.IsDailyChallenge)
            {
                _title.text = "DAILY";
                int streak = Game.DailyChallenge.CurrentStreak;
                _subtitle.text = streak > 0 ? $"Daily Challenge  •  {streak} day streak" : "Daily Challenge";
            }
            else
            {
                _title.text = Game.MegaName != null ? Game.MegaName : "LEVEL " + b.Level.Level;
                string area = Game.AreaTheme(LevelCatalog.AreaOf(b.Level.Level)).Title;
                _subtitle.text = area;
            }
            LevelTag tag = Game.CurrentTag;
            _tagPill.gameObject.SetActive(tag != LevelTag.None && !ta);
            if (tag != LevelTag.None)
            {
                Color tc = Gameplay.PuzzleManager.Hex(LevelTags.Color(tag));
                _tagBg.color = tag == LevelTag.SuperExtreme ? new Color(0.08f, 0.08f, 0.1f, 0.95f) : tc;
                _tagText.color = tag == LevelTag.SuperExtreme ? tc : Color.white;
                _tagText.text = LevelTags.Name(tag).ToUpperInvariant();
            }
            int ws = Game.Data.WinStreak;
            _streak.text = !ta && Game.Mode == Core.GameManager.PlayMode.Level && ws >= 2 ? $"{ws} WINS IN A ROW" : "";
            _heartRow.gameObject.SetActive(!ta);
            _progressBar.gameObject.SetActive(!ta);
            _timer.gameObject.SetActive(ta);
            foreach (UIButton pb in new[] { _restart, _hint, _auto, _eraser, _wand, _rotate }) pb.gameObject.SetActive(!Game.IsTimeAttack);
            if (ta)
            {
                _arrowsLeft.text = $"Score {Game.TimeAttack.Score}" + (Game.TimeAttack.Combo > 1 ? $"   x{Game.TimeAttack.Combo}" : "");
                _buyBack.gameObject.SetActive(false);
                return;
            }

            int max = Mathf.Max(b.MaxHearts, b.Hearts);
            if (_hearts.Count != max) BuildHearts(max);
            for (int i = 0; i < _hearts.Count; i++)
                _hearts[i].color = i < b.Hearts ? UITheme.Red : new Color(0.1f, 0.12f, 0.22f, 0.55f);
            if (_lastHearts > b.Hearts && b.Hearts >= 0 && b.Hearts < _hearts.Count)
                StartCoroutine(Tween.Run(0.35f, Ease.OutBack, k => _hearts[b.Hearts].transform.localScale = Vector3.one * Mathf.LerpUnclamped(1.6f, 1f, k)));
            _lastHearts = b.Hearts;
            _arrowsLeft.text = $"{b.Remaining} arrow{(b.Remaining == 1 ? "" : "s")} left";

            _gems.text = Game.Shop.Gems.ToString();
            SetPowerBadge(_hint, PowerUp.Hint);
            SetPowerBadge(_auto, PowerUp.Auto);
            SetPowerBadge(_eraser, PowerUp.Eraser);
            SetPowerBadge(_wand, PowerUp.Wand);
            SetPowerBadge(_rotate, PowerUp.Rotate);
            _eraser.Background.color = b.EraserArmed ? new Color(1f, 1f, 0.6f) : Color.white;
            _rotate.Background.color = Game.Puzzle.RotateArmed ? new Color(1f, 1f, 0.6f) : Color.white;
            bool playing = Game.Puzzle.InputEnabled && !b.Won && !b.Lost;
            _restart.SetInteractable(!_tutorialLock);
            _hint.SetInteractable(!_tutorialLock && playing);
            _auto.SetInteractable(!_tutorialLock && playing);
            _eraser.SetInteractable(!_tutorialLock && playing);
            _wand.SetInteractable(!_tutorialLock && playing);
            _rotate.SetInteractable(!_tutorialLock && playing);
            bool offer = Time.unscaledTime < _buyBackUntil && b.CanBuyBack && playing && !_tutorialLock;
            _buyBack.gameObject.SetActive(offer);
            if (offer) _buyBack.SetInteractable(Game.Currency.CanAfford(ShopManager.BuyBackPrice));
            _shop.SetInteractable(!_tutorialLock);
            _pause.SetInteractable(!_tutorialLock);
        }

        private void SetPowerBadge(UIButton b, PowerUp p)
        {
            int n = Game.Puzzle.FreeLeft(p) + Game.Shop.Owned(p);
            b.SetBadge(n > 0 ? n.ToString() : "+");
        }

        /// <summary>Tutorial disables the side buttons until free play.</summary>
        public void SetTutorialLock(bool locked)
        {
            _tutorialLock = locked;
            Refresh();
        }

        /// <summary>A short golden cheer ("Bravo!", "Chain x3!") that pops, floats up and fades.</summary>
        public void ShowCheer(string text)
        {
            if (Root == null || !gameObject.activeInHierarchy) return;
            TextMeshProUGUI t = UIFactory.Heading(Root, text, UITheme.FontTitle * 1.5f, new Color(1f, 0.86f, 0.25f));
            UIFactory.Place(t.rectTransform, new Vector2(0.5f, 0.64f), Vector2.zero, new Vector2(900f, 200f));
            t.raycastTarget = false;
            StartCoroutine(CheerAnim(t));
        }

        private System.Collections.IEnumerator CheerAnim(TextMeshProUGUI t)
        {
            float k = 0f;
            while (k < 1f && t != null)
            {
                k += Time.unscaledDeltaTime / 1.1f;
                float pop = k < 0.2f ? Mathf.Lerp(0.3f, 1.15f, k / 0.2f) : Mathf.Lerp(1.15f, 1f, Mathf.Clamp01((k - 0.2f) / 0.15f));
                t.rectTransform.localScale = Vector3.one * pop;
                t.rectTransform.anchoredPosition = new Vector2(0f, 90f * k);
                Color c = t.color; c.a = k < 0.7f ? 1f : 1f - (k - 0.7f) / 0.3f; t.color = c;
                yield return null;
            }
            if (t != null) Destroy(t.gameObject);
        }

        protected override void Update()
        {
            base.Update();
            float target = Game != null && Game.Puzzle != null ? Game.Puzzle.Progress : 0f;
            _progressShown = Mathf.MoveTowards(_progressShown, target, Time.unscaledDeltaTime * 1.8f);
            _progressFill.sizeDelta = new Vector2(Mathf.Max(20f, 470f * _progressShown), _progressFill.sizeDelta.y);
            if (_buyBack != null && _buyBack.gameObject.activeSelf && Time.unscaledTime >= _buyBackUntil) _buyBack.gameObject.SetActive(false);
            if (Game != null && Game.TimeAttack != null && _timer != null)
            {
                float left = Game.TimeAttack.TimeLeft;
                _timer.text = $"{(int)left / 60}:{(int)left % 60:00}";
                _timer.color = left < 10f && Mathf.Repeat(Time.unscaledTime * 2f, 1f) < 0.5f ? UITheme.Red : Color.white;
            }
        }

        public override bool OnBack()
        {
            if (_tutorialLock) return true;
            if (Game.Puzzle.Board != null && Game.Puzzle.Board.EraserArmed) { Game.Puzzle.CancelEraser(); return true; }
            if (Game.Puzzle.RotateArmed) { Game.Puzzle.CancelRotate(); return true; }
            Game.Pause();
            return true;
        }
    }
}
