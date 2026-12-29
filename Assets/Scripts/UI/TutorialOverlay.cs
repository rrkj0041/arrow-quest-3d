using System.Collections;
using ArrowQuest.Gameplay;
using ArrowQuest.Snake;
using ArrowQuest.Visuals;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ArrowQuest.UI
{
    /// <summary>
    /// Interactive first-level tutorial with an animated hand pointer on the level-1 heart board.
    /// Steps: tap a free arrow, tap another free arrow, learn that wrong taps cost hearts, clear
    /// the rest to reveal the picture, then a short coins/stars note on the victory screen.
    /// Skippable at any time. It has no full-screen raycast blocker so taps reach the 3D board.
    /// </summary>
    public sealed class TutorialOverlay : UIScreen
    {
        private enum Step { None, TapFree, TapFree2, FreePlay, Rewards, PathHold, PathDone, Boosters }

        /// <summary>Claim keys marking the level 2 (long-press path) and level 3 (boosters) lessons as seen.</summary>
        public const string PathTutorialKey = "tut:path";
        public const string BoosterTutorialKey = "tut:boosters";

        private Step _step;
        private int _target = -1;   // only this arrow accepts taps (-1 = any)
        private int _pointAt = -1;  // arrow under the hand / highlight
        private RectTransform _bubble;
        private TextMeshProUGUI _text;
        private RectTransform _hand;
        private UIButton _skip;
        private UIButton _gotIt;
        private Coroutine _delay;

        public override bool IsPopup => true;

        protected override void Build()
        {
            _bubble = UIFactory.Rect("Bubble", Root);
            UIFactory.Place(_bubble, new Vector2(0.5f, 1f), new Vector2(0f, -440f), new Vector2(900f, 170f));
            Image bg = UIFactory.Image(_bubble, "Bg", TextureFactory.RoundedRect, UITheme.PanelDark, true);
            UIFactory.Stretch(bg.rectTransform);
            bg.raycastTarget = true;
            _text = UIFactory.Text(_bubble, "", UITheme.FontBody, Color.white);
            UIFactory.Stretch(_text.rectTransform, 40, 40, 20, 20);

            _hand = UIFactory.Image(Root, "Hand", TextureFactory.Icon("hand"), Color.white).rectTransform;
            _hand.sizeDelta = new Vector2(150f, 150f);
            _hand.pivot = new Vector2(0.35f, 0.95f);
            _hand.GetComponent<Image>().raycastTarget = false;

            _skip = UIFactory.Button(Root, "SKIP", UITheme.Grey, new Vector2(220f, 96f), Skip, null, 40f);
            UIFactory.Place(_skip.Rect, new Vector2(1f, 1f), new Vector2(-150f, -290f), new Vector2(220f, 96f));

            _gotIt = UIFactory.Button(_bubble, "GOT IT", UITheme.Green, new Vector2(300f, 110f), Finish, null, 44f);
            UIFactory.Place(_gotIt.Rect, new Vector2(0.5f, 0f), new Vector2(0f, -40f), new Vector2(300f, 110f));
        }

        /// <summary>Starts the tutorial on the freshly loaded level 1.</summary>
        private bool _suppressed;

        /// <summary>Hides the lesson bubble, hand and SKIP while a popup (pause, shop, ...) is open.</summary>
        public void SetSuppressed(bool on)
        {
            if (!on && !_suppressed) return;
            _suppressed = on;
            foreach (Transform c in transform)
            {
                var cg = c.GetComponent<CanvasGroup>();
                if (cg == null) { if (!on) continue; cg = c.gameObject.AddComponent<CanvasGroup>(); }
                cg.alpha = on ? 0f : 1f;
                cg.blocksRaycasts = !on;
                cg.interactable = !on;
            }
        }

        public void Begin()
        {
            Game.TutorialActive = true;
            Game.Puzzle.ArrowTapped -= OnTap;
            Game.Puzzle.ArrowTapped += OnTap;
            Game.Puzzle.TapFilter = id => _target < 0 || id == _target;
            Show();
            Go(Step.TapFree);
        }

        /// <summary>Level 2: teaches the long-press path preview on a blocked arrow.</summary>
        public void BeginPathLesson()
        {
            Game.TutorialActive = true;
            Game.Puzzle.ArrowPreviewed -= OnPreview;
            Game.Puzzle.ArrowPreviewed += OnPreview;
            Show();
            Go(Step.PathHold);
        }

        /// <summary>Level 3: a short note about the boosters, then free play.</summary>
        public void BeginBoosterLesson()
        {
            Game.TutorialActive = true;
            Show();
            Go(Step.Boosters);
        }

        private void OnPreview(int id, bool clear)
        {
            if (_step != Step.PathHold) return;
            Go(Step.PathDone);
        }

        private void MarkLesson(string key)
        {
            if (Game.Data.ClaimedRewards.Add(key)) Game.SaveNow();
        }

        private void Go(Step step)
        {
            _step = step;
            if (_pointAt >= 0) Game.Puzzle.HighlightArrow(_pointAt, false);
            _pointAt = -1;
            _target = -1;
            _gotIt.gameObject.SetActive(false);
            _skip.gameObject.SetActive(step != Step.Rewards && step != Step.Boosters && step != Step.PathDone);
            Game.UI.Gameplay.SetTutorialLock(step != Step.FreePlay && step != Step.Rewards && step != Step.PathDone && step != Step.Boosters);
            switch (step)
            {
                case Step.TapFree:
                    Say("Tap an arrow with a clear path. It slides out along its own trail!");
                    PointAtFree();
                    break;
                case Step.TapFree2:
                    Say("Great! Arrows can only leave if nothing is in front of their head.");
                    PointAtFree();
                    break;
                case Step.FreePlay:
                    Say("A blocked tap costs a heart. Clear every arrow to reveal the picture!");
                    _hand.gameObject.SetActive(false);
                    if (_delay != null) StopCoroutine(_delay);
                    _delay = StartCoroutine(After(4f, () => { if (_step == Step.FreePlay) _bubble.gameObject.SetActive(false); }));
                    break;
                case Step.PathHold:
                    Say("Not sure which arrow can go? PRESS AND HOLD an arrow to see its path. Green = free way, red = blocked.");
                    PointAtBlocked();
                    break;
                case Step.PathDone:
                    MarkLesson(PathTutorialKey);
                    Say("That's it! Red arrows flash to show what is in the way. Hold any arrow, any time.");
                    _hand.gameObject.SetActive(false);
                    Game.TutorialActive = false;
                    if (_delay != null) StopCoroutine(_delay);
                    _delay = StartCoroutine(After(4f, () => { if (_step == Step.PathDone) End(); }));
                    break;
                case Step.Boosters:
                    MarkLesson(BoosterTutorialKey);
                    _bubble.anchorMin = _bubble.anchorMax = new Vector2(0.5f, 0f);
                    _bubble.anchoredPosition = new Vector2(0f, 420f);
                    Say("Stuck? Boosters below: Hint shows a free arrow, Wand clears 3, Rotate turns an arrow to a free way.");
                    _hand.gameObject.SetActive(false);
                    _gotIt.gameObject.SetActive(true);
                    break;
                case Step.Rewards:
                    _bubble.gameObject.SetActive(true);
                    _bubble.anchorMin = _bubble.anchorMax = new Vector2(0.5f, 0f);
                    _bubble.anchoredPosition = new Vector2(0f, 200f);
                    Say("Keep hearts for more stars. Coins buy Hints, Auto and Eraser in the shop!");
                    _hand.gameObject.SetActive(false);
                    _gotIt.gameObject.SetActive(true);
                    break;
            }
        }

        private void Say(string text)
        {
            _bubble.gameObject.SetActive(true);
            _text.text = text;
        }

        private void PointAtBlocked()
        {
            SnakeBoard b = Game.Puzzle.Board;
            if (b == null) { Go(Step.PathDone); return; }
            int id = -1;
            foreach (int q in b.LiveIds) if (!b.IsFree(q)) { id = q; break; }
            if (id < 0) { Go(Step.PathDone); return; }
            _pointAt = id;
            _target = -1;
            _hand.gameObject.SetActive(true);
        }

        private void PointAtFree()
        {
            SnakeBoard b = Game.Puzzle.Board;
            var free = b != null ? b.FreeIds() : null;
            if (free == null || free.Count == 0) { Go(Step.FreePlay); return; }
            int id = free[free.Count / 2];
            _target = id;
            _pointAt = id;
            Game.Puzzle.HighlightArrow(id, true);
            _hand.gameObject.SetActive(true);
        }

        private void OnTap(int id, SnakeTapResult result)
        {
            if (result != SnakeTapResult.Removed) return;
            if (_step == Step.TapFree) Go(Step.TapFree2);
            else if (_step == Step.TapFree2) Go(Step.FreePlay);
        }

        private IEnumerator After(float seconds, System.Action action)
        {
            yield return new WaitForSecondsRealtime(seconds);
            _delay = null;
            action();
        }

        /// <summary>Called by GameManager after the victory screen appears.</summary>
        public void OnVictory()
        {
            if (_step == Step.PathHold || _step == Step.PathDone || _step == Step.Boosters)
            {
                if (_step == Step.PathHold) MarkLesson(PathTutorialKey);
                End();
                return;
            }
            Game.CompleteTutorial();
            Unhook();
            Show();
            Go(Step.Rewards);
        }

        private void Skip()
        {
            if (_step == Step.PathHold) MarkLesson(PathTutorialKey);
            else Game.SkipTutorial();
            End();
        }

        private void Finish() => End();

        /// <summary>
        /// Called when the player leaves the level (menu, map, retry, another mode): closes an
        /// open lesson so its bubble does not stay over other screens. The lesson comes back the
        /// next time its level is played, unless it was already marked as seen.
        /// </summary>
        public void CancelLesson()
        {
            if (!IsVisible && _step == Step.None) return;
            End();
        }

        private void End()
        {
            Unhook();
            if (_pointAt >= 0 && Game.Puzzle != null) Game.Puzzle.HighlightArrow(_pointAt, false);
            _pointAt = -1;
            _target = -1;
            _step = Step.None;
            Game.TutorialActive = false;
            Game.UI.Gameplay.SetTutorialLock(false);
            _bubble.gameObject.SetActive(true);
            _bubble.anchorMin = _bubble.anchorMax = new Vector2(0.5f, 1f);
            _bubble.anchoredPosition = new Vector2(0f, -470f);
            Hide();
        }

        private void Unhook()
        {
            if (Game.Puzzle != null)
            {
                Game.Puzzle.ArrowTapped -= OnTap;
                Game.Puzzle.ArrowPreviewed -= OnPreview;
                Game.Puzzle.TapFilter = null;
            }
            if (_delay != null) { StopCoroutine(_delay); _delay = null; }
        }

        protected override void OnHide()
        {
            if (_step != Step.None && _step != Step.Rewards)
            {
                Unhook();
                Game.TutorialActive = false;
                _step = Step.None;
            }
        }

        protected override void Update()
        {
            base.Update();
            if (!_hand.gameObject.activeSelf || _pointAt < 0) return;
            SnakeArrowView view = Game.Puzzle.ViewAt(_pointAt);
            Camera cam = Game.Rig != null ? Game.Rig.Camera : Camera.main;
            if (view == null || cam == null) { _hand.gameObject.SetActive(false); return; }
            Vector3 screen = cam.WorldToScreenPoint(Game.Puzzle.ArrowWorldPosition(_pointAt));
            RectTransformUtility.ScreenPointToLocalPointInRectangle(Root, screen, null, out Vector2 local);
            float bob = Mathf.Abs(Mathf.Sin(Time.unscaledTime * 4f)) * 30f;
            _hand.anchorMin = _hand.anchorMax = new Vector2(0.5f, 0.5f);
            _hand.anchoredPosition = local + new Vector2(20f, -20f - bob);
        }
    }
}
