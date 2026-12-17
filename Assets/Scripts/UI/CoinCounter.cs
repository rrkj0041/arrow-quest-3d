using ArrowQuest.Visuals;
using TMPro;
using UnityEngine;

namespace ArrowQuest.UI
{
    /// <summary>Coin balance display that counts up/down smoothly and pulses when coins arrive.</summary>
    public sealed class CoinCounter : MonoBehaviour
    {
        public TextMeshProUGUI Label;
        public RectTransform CoinIcon;

        private float _shown;
        private long _target;
        private bool _initialized;

        public void SetImmediate(long value)
        {
            _target = value;
            _shown = value;
            _initialized = true;
            Label.text = Format(value);
        }

        public void SetTarget(long value)
        {
            if (!_initialized)
            {
                SetImmediate(value);
                return;
            }
            _target = value;
        }

        public void Pulse()
        {
            if (CoinIcon == null || !isActiveAndEnabled) return;
            // Restart from the rest scale so overlapping pulses never compound.
            if (_pulse != null) StopCoroutine(_pulse);
            CoinIcon.localScale = Vector3.one;
            _pulse = StartCoroutine(Tween.Punch(CoinIcon, 0.3f, 0.25f));
        }

        private Coroutine _pulse;

        private void OnDisable()
        {
            _pulse = null;
            if (CoinIcon != null) CoinIcon.localScale = Vector3.one;
        }

        private void Update()
        {
            if (Mathf.Approximately(_shown, _target)) return;
            float speed = Mathf.Max(30f, Mathf.Abs(_target - _shown) * 4f);
            _shown = Mathf.MoveTowards(_shown, _target, speed * Time.unscaledDeltaTime);
            Label.text = Format((long)Mathf.Round(_shown));
        }

        private static string Format(long v) => v >= 100000 ? (v / 1000) + "K" : v.ToString("N0");
    }
}
