using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace ArrowQuest.Controls
{
    /// <summary>
    /// One place that reads mouse, touch and keyboard (classic Input Manager, works in the
    /// Editor, WebGL and Android). Mouse events are also produced by touches
    /// (Input.simulateMouseWithTouches), so desktop and mobile share one code path.
    /// Pointer presses that start over UI are ignored by the 3D world.
    /// </summary>
    public sealed class InputManager : MonoBehaviour
    {
        public const float DragThresholdPixels = 18f;
        /// <summary>Hold this long without moving to get a long press (path preview).</summary>
        public const float LongPressSeconds = 0.38f;
        private float _downTime;
        private bool _longPressed;

        /// <summary>True while a long press is held (the release will not count as a tap or a pan).</summary>
        public bool IsLongPressing => _longPressed && _pointerDown;

        private bool _pointerDown;
        private bool _pressStartedOverUi;
        private Vector2 _downPos;
        private Vector2 _lastPos;

        public bool IsPointerDown => _pointerDown && !_pressStartedOverUi;
        public bool IsDragging { get; private set; }
        public Vector2 PointerPosition => UnityEngine.Input.mousePosition;

        /// <summary>World-relevant press (not over UI).</summary>
        public event Action<Vector2> PointerDown;
        /// <summary>Release; second arg true when the press was a tap (no drag).</summary>
        public event Action<Vector2, bool> PointerUp;
        /// <summary>Pointer held still for <see cref="LongPressSeconds"/> (not over UI, one finger).</summary>
        public event Action<Vector2> LongPress;
        /// <summary>The long-pressed pointer was released.</summary>
        public event Action LongPressEnd;
        /// <summary>Any press or key: resets the idle-hint timer.</summary>
        public event Action AnyInput;
        /// <summary>Drag delta in pixels since the last frame.</summary>
        public event Action<Vector2> Drag;
        public event Action Back;          // Escape key / Android back button
        public event Action UndoKey;       // Z or Backspace
        public event Action RestartKey;    // R
        public event Action HintKey;       // H
        public event Action<Vector2Int> NavigateKey; // arrow keys / WASD
        public event Action ConfirmKey;    // Space / Enter

        public bool KeyboardEnabled { get; set; } = true;

        public static bool IsOverUi()
        {
            EventSystem es = EventSystem.current;
            if (es == null) return false;
            if (UnityEngine.Input.touchCount > 0)
            {
                for (int i = 0; i < UnityEngine.Input.touchCount; i++)
                    if (es.IsPointerOverGameObject(UnityEngine.Input.GetTouch(i).fingerId)) return true;
                return false;
            }
            return es.IsPointerOverGameObject();
        }

        private void Update()
        {
            Vector2 pos = UnityEngine.Input.mousePosition;
            if (UnityEngine.Input.GetMouseButtonDown(0))
            {
                _pointerDown = true;
                _pressStartedOverUi = IsOverUi();
                _downPos = _lastPos = pos;
                _downTime = Time.unscaledTime;
                _longPressed = false;
                IsDragging = false;
                AnyInput?.Invoke();
                if (!_pressStartedOverUi) PointerDown?.Invoke(pos);
            }
            else if (_pointerDown && UnityEngine.Input.GetMouseButton(0))
            {
                if (!_pressStartedOverUi)
                {
                    if (!IsDragging && !_longPressed && (pos - _downPos).magnitude > DragThresholdPixels * Mathf.Max(1f, Screen.dpi / 160f)) IsDragging = true;
                    if (IsDragging && pos != _lastPos) Drag?.Invoke(pos - _lastPos);
                    if (!IsDragging && !_longPressed && UnityEngine.Input.touchCount <= 1 && Time.unscaledTime - _downTime >= LongPressSeconds)
                    {
                        _longPressed = true;
                        LongPress?.Invoke(_downPos);
                    }
                }
                _lastPos = pos;
            }
            if (_pointerDown && UnityEngine.Input.GetMouseButtonUp(0))
            {
                _pointerDown = false;
                if (_longPressed)
                {
                    _longPressed = false;
                    LongPressEnd?.Invoke();
                    if (!_pressStartedOverUi) PointerUp?.Invoke(pos, false);
                }
                else if (!_pressStartedOverUi) PointerUp?.Invoke(pos, !IsDragging);
                IsDragging = false;
            }
            if (UnityEngine.Input.touchCount > 1 && _longPressed)
            {
                _longPressed = false; // a second finger means pinch: drop the preview
                LongPressEnd?.Invoke();
            }
            if (UnityEngine.Input.anyKeyDown) AnyInput?.Invoke();

            if (UnityEngine.Input.GetKeyDown(KeyCode.Escape)) Back?.Invoke();
            if (!KeyboardEnabled) return;
            if (UnityEngine.Input.GetKeyDown(KeyCode.Z) || UnityEngine.Input.GetKeyDown(KeyCode.Backspace)) UndoKey?.Invoke();
            if (UnityEngine.Input.GetKeyDown(KeyCode.R)) RestartKey?.Invoke();
            if (UnityEngine.Input.GetKeyDown(KeyCode.H)) HintKey?.Invoke();
            if (UnityEngine.Input.GetKeyDown(KeyCode.Space) || UnityEngine.Input.GetKeyDown(KeyCode.Return) || UnityEngine.Input.GetKeyDown(KeyCode.KeypadEnter)) ConfirmKey?.Invoke();
            if (UnityEngine.Input.GetKeyDown(KeyCode.UpArrow) || UnityEngine.Input.GetKeyDown(KeyCode.W)) NavigateKey?.Invoke(Vector2Int.up);
            if (UnityEngine.Input.GetKeyDown(KeyCode.DownArrow) || UnityEngine.Input.GetKeyDown(KeyCode.S)) NavigateKey?.Invoke(Vector2Int.down);
            if (UnityEngine.Input.GetKeyDown(KeyCode.LeftArrow) || UnityEngine.Input.GetKeyDown(KeyCode.A)) NavigateKey?.Invoke(Vector2Int.left);
            if (UnityEngine.Input.GetKeyDown(KeyCode.RightArrow) || UnityEngine.Input.GetKeyDown(KeyCode.D)) NavigateKey?.Invoke(Vector2Int.right);
        }
    }
}
