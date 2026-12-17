using System.Collections;
using ArrowQuest.Gameplay;
using ArrowQuest.Puzzle;
using ArrowQuest.Visuals;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ArrowQuest.UI
{
    /// <summary>
    /// Interactive first-level tutorial with an animated hand pointer. Level 1 layout:
    /// arrow 0 (pointing right) is blocked by arrow 1 (pointing up); arrow 2 is free.
    /// Steps: tap a free arrow, see a blocked arrow bounce, clear the blocker, clear the rest,
    /// then a short coins/stars explanation on the victory screen. Skippable at any time.
    /// It has no full-screen raycast blocker so taps reach the 3D board.
    /// </summary>
    public sealed class TutorialOverlay : UIScreen
    {
        private enum Step { None, TapFree, TapBlocked, ClearBlocker, FreePlay, Rewards }

        private const int FreeArrow = 2, BlockedArrow = 0, BlockerArrow = 1;

        private Step _step;
        private int _target = -1;   // only this arrow accepts taps (-1 = any)
        private int _pointAt = -1;  // arrow under the hand / highlight
        private RectTransform _bubble;
        private TextMeshProUGUI _text;
        private RectTransform _hand;
        private UIButton _skip;
        private UIButton _gotIt;
        private Coroutine _delay;

        public override bool IsPopup => true; // shown directly; never hidden by ShowScreen

        protected override void Build()
        {
            _bubble = UIFactory.Rect("Bubble", Root);
            UIFactory.Place(_bubble, new Vector2(0.5f, 1f), new Vector2(0f, -360f), new Vector2(900f, 200f));
            Image bg = UIFactory.Image(_bubble, "Bg", TextureFactory.RoundedRect, UITheme.PanelDark, true);
            UIFactory.Stretch(bg.rectTransform);
            bg.raycastTarget = true;
            _text = UIFactory.Text(_bubble, "", UITheme.FontBody, Color.white);
            UIFactory.Stretch(_text.rectTransform, 40, 40, 20, 20);

            _hand = UIFactory.Image(Root, "Hand", TextureFactory.Icon("hand"), Color.white).rectTransform;
            _hand.sizeDelta = new Vector2(150f, 150f);
            _hand.pivot = new Vector2(0.35f, 0.95f);

            _skip = UIFactory.Button(Root, "SKIP", UITheme.Grey, new Vector2(220f, 96f), Skip, null, 40f);
            UIFactory.Place(_skip.Rect, new Vector2(1f, 1f), new Vector2(-150f, -200f), new Vector2(220f, 96f));

            _gotIt = UIFactory.Button(_bubble, "GOT IT", UITheme.Green, new Vector2(300f, 110f), Finish, null, 44f);
            UIFactory.Place(_gotIt.Rect, new Vector2(0.5f, 0f), new Vector2(0f, -40f), new Vector2(300f, 110f));
        }

        /// <summary>Starts the tutorial on the freshly loaded level 1.</summary>
        public void Begin()
        {
            Game.TutorialActive = true;
            Game.Puzzle.MoveAnimated -= OnMove;
            Game.Puzzle.MoveAnimated += OnMove;
            Game.Selection.TapFilter = id => _target < 0 || id == _target;
            Show();
            Go(Step.TapFree);
        }

        private void Go(Step step)
        {
            _step = step;
            if (_pointAt >= 0) Game.Puzzle.HighlightArrow(_pointAt, false);
            _pointAt = -1;
            _target = -1;
            _gotIt.gameObject.SetActive(false);
            _skip.gameObject.SetActive(step != Step.Rewards);
            Game.UI.Gameplay.SetTutorialLock(step != Step.FreePlay && step != Step.Rewards);
            switch (step)
            {
                case Step.TapFree:
                    Say("Tap an arrow to slide it off the board!");
                    Point(FreeArrow);
                    break;
                case Step.TapBlocked:
                    Say("This arrow's path is blocked. Tap it and see!");
                    Point(BlockedArrow);
                    break;
                case Step.ClearBlocker:
                    Say("Blocked arrows bounce back. Clear the way first!");
                    Point(BlockerArrow);
                    break;
                case Step.FreePlay:
                    Say("Now clear the last arrow. Fewer moves = more stars!");
                    Point(BlockedArrow);
                    _target = -1; // any tap allowed from here
                    break;
                case Step.Rewards:
                    _bubble.anchorMin = _bubble.anchorMax = new Vector2(0.5f, 0f);
                    _bubble.anchoredPosition = new Vector2(0f, 200f);
                    Say("Win levels to earn coins and up to 3 stars. Use coins for hints!");
                    _hand.gameObject.SetActive(false);
                    _gotIt.gameObject.SetActive(true);
                    break;
            }
        }

        private void Say(string text) => _text.text = text;

        private void Point(int arrowId)
        {
            _target = arrowId;
            _pointAt = arrowId;
            Game.Puzzle.HighlightArrow(arrowId, true);
            _hand.gameObject.SetActive(true);
        }

        private void OnMove(MoveResult move)
        {
            switch (_step)
            {
                case Step.TapFree when move.Outcome == MoveOutcome.Exited:
                    Go(Step.TapBlocked);
                    break;
                case Step.TapBlocked when move.Outcome == MoveOutcome.Blocked:
                    _target = int.MaxValue; // no taps during the short pause
                    Game.Puzzle.HighlightArrow(BlockedArrow, false);
                    _pointAt = -1;
                    _hand.gameObject.SetActive(false);
                    if (_delay != null) StopCoroutine(_delay);
                    _delay = StartCoroutine(After(0.7f, () => Go(Step.ClearBlocker)));
                    break;
                case Step.ClearBlocker when move.Outcome == MoveOutcome.Exited:
                    Go(Step.FreePlay);
                    break;
            }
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
            Game.CompleteTutorial();
            Unhook();
            Show();
            Go(Step.Rewards);
        }

        private void Skip()
        {
            Game.SkipTutorial();
            End();
        }

        private void Finish() => End();

        private void End()
        {
            Unhook();
            if (_pointAt >= 0) Game.Puzzle.HighlightArrow(_pointAt, false);
            _pointAt = -1;
            _target = -1;
            _step = Step.None;
            Game.TutorialActive = false;
            Game.UI.Gameplay.SetTutorialLock(false);
            _bubble.anchorMin = _bubble.anchorMax = new Vector2(0.5f, 1f);
            _bubble.anchoredPosition = new Vector2(0f, -360f);
            Hide();
        }

        private void Unhook()
        {
            if (Game.Puzzle != null) Game.Puzzle.MoveAnimated -= OnMove;
            Game.Selection.TapFilter = null;
            if (_delay != null) { StopCoroutine(_delay); _delay = null; }
        }

        protected override void OnHide()
        {
            if (_step != Step.None && _step != Step.Rewards)
            {
                // Left the level mid-tutorial (e.g. went home): clean up without marking complete.
                Unhook();
                Game.TutorialActive = false;
                _step = Step.None;
            }
        }

        protected override void Update()
        {
            base.Update();
            if (!_hand.gameObject.activeSelf || _pointAt < 0) return;
            ArrowController view = Game.Puzzle.ViewAt(_pointAt);
            Camera cam = Game.Rig != null ? Game.Rig.Camera : Camera.main;
            if (view == null || cam == null) { _hand.gameObject.SetActive(false); return; }
            Vector3 screen = cam.WorldToScreenPoint(view.transform.position);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(Root, screen, null, out Vector2 local);
            float bob = Mathf.Abs(Mathf.Sin(Time.unscaledTime * 4f)) * 30f;
            _hand.anchorMin = _hand.anchorMax = new Vector2(0.5f, 0.5f);
            _hand.anchoredPosition = local + new Vector2(20f, -20f - bob);
        }
    }
}
