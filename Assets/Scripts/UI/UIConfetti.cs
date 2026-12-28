using UnityEngine;
using UnityEngine.UI;
using ArrowQuest.Visuals;

namespace ArrowQuest.UI
{
    /// <summary>Burst of colourful paper pieces and stars (win celebration).</summary>
    public static class UIConfetti
    {
        private static readonly Color[] Palette =
        {
            new Color(1f, 0.82f, 0.2f), new Color(1f, 0.38f, 0.45f), new Color(0.35f, 0.85f, 1f),
            new Color(0.55f, 1f, 0.5f), new Color(0.85f, 0.55f, 1f), Color.white
        };

        public static void Burst(RectTransform parent, Vector2 origin, int count)
        {
            for (int i = 0; i < count; i++)
            {
                bool star = i % 5 == 0;
                Image img = UIFactory.Image(parent, "Confetti", star ? TextureFactory.StarSprite : null, star ? Color.white : Palette[Random.Range(0, Palette.Length)]);
                img.raycastTarget = false;
                float size = star ? Random.Range(34f, 56f) : Random.Range(16f, 30f);
                img.rectTransform.sizeDelta = star ? new Vector2(size, size) : new Vector2(size, size * Random.Range(0.45f, 0.8f));
                img.rectTransform.anchorMin = img.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
                img.rectTransform.anchoredPosition = origin + Random.insideUnitCircle * 40f;
                var piece = img.gameObject.AddComponent<ConfettiPiece>();
                float ang = Random.Range(20f, 160f) * Mathf.Deg2Rad;
                float speed = Random.Range(650f, 1700f);
                piece.Vel = new Vector2(Mathf.Cos(ang) * speed, Mathf.Sin(ang) * speed);
                piece.Spin = Random.Range(-420f, 420f);
                piece.Life = Random.Range(1.6f, 2.6f);
                piece.Img = img;
            }
        }
    }

    public sealed class ConfettiPiece : MonoBehaviour
    {
        public Vector2 Vel; public float Spin, Life; public Image Img;
        private float _t;

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;
            _t += dt;
            Vel.y -= 2200f * dt;
            Vel.x *= Mathf.Exp(-0.9f * dt);
            Vel.y *= Mathf.Exp(-0.35f * dt);
            var rt = (RectTransform)transform;
            rt.anchoredPosition += Vel * dt;
            rt.Rotate(0f, 0f, Spin * dt);
            Color c = Img.color; c.a = Mathf.Clamp01((Life - _t) / 0.5f); Img.color = c;
            if (_t >= Life) Destroy(gameObject);
        }
    }
}