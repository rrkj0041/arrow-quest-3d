using System;
using ArrowQuest.Controls;
using ArrowQuest.Puzzle;
using UnityEngine;

namespace ArrowQuest.Gameplay
{
    /// <summary>
    /// Turns pointer and keyboard input into arrow taps. Press lifts and lights the arrow under
    /// the pointer; releasing over the same arrow taps it (sliding off cancels). Desktop mice get
    /// a hover lift. Keyboard: arrow keys / WASD move a focus cursor, Space / Enter taps.
    /// </summary>
    public sealed class ArrowSelectionManager : MonoBehaviour
    {
        private PuzzleManager _puzzle;
        private InputManager _input;
        private Camera _cam;
        private ArrowController _pressed;
        private ArrowController _hover;
        private Vector2Int _cursor = new Vector2Int(-1, -1);
        private readonly RaycastHit[] _hits = new RaycastHit[8];

        public bool Enabled { get; set; }
        /// <summary>Optional filter (tutorial): return false to refuse a tap on this arrow id.</summary>
        public Func<int, bool> TapFilter;
        public event Action<int> ArrowTapped;

        public void Initialize(PuzzleManager puzzle, InputManager input, Camera cam)
        {
            _puzzle = puzzle;
            _input = input;
            _cam = cam;
            _input.PointerDown += OnDown;
            _input.PointerUp += OnUp;
            _input.NavigateKey += OnNavigate;
            _input.ConfirmKey += OnConfirm;
        }

        private bool Active => Enabled && _puzzle.InputEnabled && _puzzle.Session != null && _puzzle.Session.Status == SessionStatus.Playing;

        private ArrowController Pick(Vector2 screen)
        {
            Ray ray = _cam.ScreenPointToRay(screen);
            int n = Physics.RaycastNonAlloc(ray, _hits, 200f, ~0, QueryTriggerInteraction.Ignore);
            ArrowController best = null;
            float bestDist = float.MaxValue;
            for (int i = 0; i < n; i++)
            {
                var a = _hits[i].collider.GetComponent<ArrowController>();
                if (a == null || !a.gameObject.activeInHierarchy) continue;
                if (_hits[i].distance < bestDist)
                {
                    best = a;
                    bestDist = _hits[i].distance;
                }
            }
            return best;
        }

        private void OnDown(Vector2 pos)
        {
            if (!Active) return;
            _pressed = Pick(pos);
            if (_pressed != null) _pressed.SetPressed(true);
        }

        private void OnUp(Vector2 pos, bool isTap)
        {
            ArrowController pressed = _pressed;
            _pressed = null;
            if (pressed == null) return;
            pressed.SetPressed(false);
            if (!Active || !isTap) return;
            ArrowController under = Pick(pos);
            if (under != pressed) return;
            Tap(pressed.Id);
        }

        private void Tap(int id)
        {
            if (TapFilter != null && !TapFilter(id)) return;
            _puzzle.TapArrow(id);
            ArrowTapped?.Invoke(id);
        }

        private void Update()
        {
            // Mouse hover lift (desktop / WebGL). Skipped on touch devices.
            if (!Active || UnityEngine.Input.touchSupported && UnityEngine.Input.touchCount > 0 || _input.IsPointerDown)
            {
                SetHover(null);
                return;
            }
            if (InputManager.IsOverUi()) { SetHover(null); return; }
            SetHover(Pick(UnityEngine.Input.mousePosition));
        }

        private void SetHover(ArrowController a)
        {
            if (a == _hover) return;
            if (_hover != null && _hover != _pressed) _hover.SetHover(false);
            _hover = a;
            if (_hover != null && _hover != _pressed) _hover.SetHover(true);
        }

        // ------------------------------------------------------------------ Keyboard
        private void OnNavigate(Vector2Int dir)
        {
            if (!Active) return;
            BoardState b = _puzzle.Session.Board;
            if (_cursor.x < 0 || _cursor.x >= b.Width || _cursor.y < 0 || _cursor.y >= b.Height)
                _cursor = new Vector2Int(b.Width / 2, b.Height / 2);
            else
                _cursor = new Vector2Int(Mathf.Clamp(_cursor.x + dir.x, 0, b.Width - 1), Mathf.Clamp(_cursor.y + dir.y, 0, b.Height - 1));
            int cell = b.GetCell(_cursor.x, _cursor.y);
            SetHover(cell >= 0 ? _puzzle.ViewAt(cell) : null);
        }

        private void OnConfirm()
        {
            if (!Active || _cursor.x < 0) return;
            BoardState b = _puzzle.Session.Board;
            if (!b.IsInside(_cursor.x, _cursor.y)) return;
            int cell = b.GetCell(_cursor.x, _cursor.y);
            if (cell >= 0) Tap(cell);
        }

        public void ResetCursor()
        {
            _cursor = new Vector2Int(-1, -1);
            SetHover(null);
        }
    }
}
