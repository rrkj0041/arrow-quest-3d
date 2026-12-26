using UnityEngine;

namespace ArrowQuest.UI
{
    /// <summary>Light "pop with a little bounce" every time a popup panel is shown (sample look).</summary>
    public sealed class PopupBounce : MonoBehaviour
    {
        private const float Duration = 0.38f;
        private float _t;
        private Vector3 _base = Vector3.one;
        private bool _init;

        private void OnEnable()
        {
            if (!_init) { _base = transform.localScale; _init = true; }
            _t = 0f;
            transform.localScale = _base * 0.7f;
        }

        private void OnDisable()
        {
            if (_init) transform.localScale = _base;
        }

        private void Update()
        {
            if (_t >= Duration) return;
            _t += Time.unscaledDeltaTime;
            float k = Mathf.Clamp01(_t / Duration);
            const float c1 = 2.2f, c3 = c1 + 1f;
            float e = 1f + c3 * Mathf.Pow(k - 1f, 3f) + c1 * Mathf.Pow(k - 1f, 2f); // ease-out-back
            transform.localScale = _base * Mathf.LerpUnclamped(0.7f, 1f, e);
        }
    }
}
