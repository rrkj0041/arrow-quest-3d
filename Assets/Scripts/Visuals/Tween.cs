using System;
using System.Collections;
using UnityEngine;

namespace ArrowQuest.Visuals
{
    /// <summary>Easing curves used by all procedural animations.</summary>
    public static class Ease
    {
        public static float Linear(float t) => t;
        public static float OutQuad(float t) => 1f - (1f - t) * (1f - t);
        public static float InQuad(float t) => t * t;
        public static float InOutQuad(float t) => t < 0.5f ? 2f * t * t : 1f - Mathf.Pow(-2f * t + 2f, 2f) / 2f;
        public static float OutCubic(float t) => 1f - Mathf.Pow(1f - t, 3f);
        public static float InOutCubic(float t) => t < 0.5f ? 4f * t * t * t : 1f - Mathf.Pow(-2f * t + 2f, 3f) / 2f;

        public static float OutBack(float t)
        {
            const float c1 = 1.70158f;
            const float c3 = c1 + 1f;
            return 1f + c3 * Mathf.Pow(t - 1f, 3f) + c1 * Mathf.Pow(t - 1f, 2f);
        }

        public static float OutElastic(float t)
        {
            const float c4 = (2f * Mathf.PI) / 3f;
            if (t <= 0f) return 0f;
            if (t >= 1f) return 1f;
            return Mathf.Pow(2f, -10f * t) * Mathf.Sin((t * 10f - 0.75f) * c4) + 1f;
        }

        public static float OutBounce(float t)
        {
            const float n1 = 7.5625f;
            const float d1 = 2.75f;
            if (t < 1f / d1) return n1 * t * t;
            if (t < 2f / d1) { t -= 1.5f / d1; return n1 * t * t + 0.75f; }
            if (t < 2.5f / d1) { t -= 2.25f / d1; return n1 * t * t + 0.9375f; }
            t -= 2.625f / d1;
            return n1 * t * t + 0.984375f;
        }
    }

    /// <summary>
    /// Lightweight coroutine tweens (no third-party tween library needed).
    /// Use with <c>StartCoroutine(Tween.Run(...))</c>. Uses unscaled time so UI keeps
    /// animating while gameplay is paused.
    /// </summary>
    public static class Tween
    {
        public static IEnumerator Run(float duration, Func<float, float> ease, Action<float> step, Action done = null, bool unscaled = true)
        {
            float t = 0f;
            if (duration <= 0f)
            {
                step(1f);
                done?.Invoke();
                yield break;
            }
            while (t < duration)
            {
                step(ease(Mathf.Clamp01(t / duration)));
                yield return null;
                t += unscaled ? Time.unscaledDeltaTime : Time.deltaTime;
            }
            step(1f);
            done?.Invoke();
        }

        public static IEnumerator Delay(float seconds, Action done)
        {
            float t = 0f;
            while (t < seconds)
            {
                yield return null;
                t += Time.unscaledDeltaTime;
            }
            done?.Invoke();
        }

        public static IEnumerator Scale(Transform target, Vector3 from, Vector3 to, float duration, Func<float, float> ease)
        {
            return Run(duration, ease, k =>
            {
                if (target != null) target.localScale = Vector3.LerpUnclamped(from, to, k);
            });
        }

        public static IEnumerator Punch(Transform target, float amount, float duration)
        {
            Vector3 baseScale = target.localScale;
            return Run(duration, Ease.Linear, k =>
            {
                if (target == null) return;
                float s = 1f + amount * Mathf.Sin(k * Mathf.PI) * (1f - k * 0.5f);
                target.localScale = baseScale * s;
            }, () => { if (target != null) target.localScale = baseScale; });
        }

        public static IEnumerator Shake(Transform target, float magnitude, float duration)
        {
            Vector3 basePos = target.localPosition;
            return Run(duration, Ease.Linear, k =>
            {
                if (target == null) return;
                float damp = 1f - k;
                float x = Mathf.Sin(k * Mathf.PI * 8f) * magnitude * damp;
                target.localPosition = basePos + new Vector3(x, 0f, 0f);
            }, () => { if (target != null) target.localPosition = basePos; });
        }

        public static IEnumerator Fade(CanvasGroup group, float from, float to, float duration)
        {
            return Run(duration, Ease.OutQuad, k =>
            {
                if (group != null) group.alpha = Mathf.Lerp(from, to, k);
            });
        }
    }
}
