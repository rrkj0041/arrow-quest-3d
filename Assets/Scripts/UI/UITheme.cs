using UnityEngine;

namespace ArrowQuest.UI
{
    /// <summary>Single source of truth for UI colors and sizes (winter palette: sky blue, snow white, deep blue, bright accents).</summary>
    public static class UITheme
    {
        public static readonly Vector2 ReferenceResolution = new Vector2(1080f, 1920f);

        // Backgrounds
        public static readonly Color BgTop = new Color(0.20f, 0.52f, 0.92f);
        public static readonly Color BgBottom = new Color(0.05f, 0.14f, 0.38f);
        public static readonly Color Dim = new Color(0.02f, 0.06f, 0.18f, 0.66f);

        // Panels (frosty blue glossy card)
        public static Color PanelTop => Visuals.SampleLook.Enabled ? (Visuals.SampleLook.BoardMode == 1 ? new Color(0.36f, 0.58f, 0.98f) : new Color(0.50f, 0.36f, 0.95f)) : new Color(0.55f, 0.80f, 1.00f);
        public static Color PanelBottom => Visuals.SampleLook.Enabled ? (Visuals.SampleLook.BoardMode == 1 ? new Color(0.10f, 0.24f, 0.70f) : new Color(0.18f, 0.12f, 0.58f)) : new Color(0.22f, 0.46f, 0.92f);
        public static Color PanelBorder => Visuals.SampleLook.Enabled ? (Visuals.SampleLook.BoardMode == 1 ? new Color(0.80f, 0.93f, 1.00f) : new Color(0.62f, 0.95f, 1.00f)) : new Color(0.90f, 0.97f, 1.00f);
        /// <summary>Text colour on HUD plates: warm brown on the cream plates of the open board look, white otherwise.</summary>
        public static Color PlateText => Visuals.SampleLook.Simple ? new Color(0.45f, 0.20f, 0.05f) : Color.white;
        public static readonly Color PanelDark = new Color(0.06f, 0.16f, 0.40f, 0.88f);
        public static readonly Color Ribbon = new Color(1.00f, 0.55f, 0.15f);

        // Buttons
        public static readonly Color Green = new Color(0.36f, 0.84f, 0.30f);
        public static readonly Color Orange = new Color(1.00f, 0.58f, 0.14f);
        public static readonly Color Yellow = new Color(1.00f, 0.80f, 0.16f);
        public static readonly Color Blue = new Color(0.22f, 0.60f, 1.00f);
        public static readonly Color Cyan = new Color(0.20f, 0.80f, 0.95f);
        public static readonly Color Purple = new Color(0.58f, 0.38f, 0.96f);
        public static readonly Color Pink = new Color(1.00f, 0.42f, 0.64f);
        public static readonly Color Red = new Color(0.95f, 0.30f, 0.32f);
        public static readonly Color Grey = new Color(0.52f, 0.58f, 0.70f);

        // Text
        public static readonly Color Text = Color.white;
        public static readonly Color TextSoft = new Color(0.86f, 0.93f, 1f);
        public static readonly Color Heading = new Color(1.00f, 0.86f, 0.20f);
        public static readonly Color Outline = new Color(0.04f, 0.16f, 0.42f);
        public static readonly Color Gold = new Color(1.00f, 0.80f, 0.18f);

        // Sizes (reference pixels at 1080x1920)
        public const float FontHuge = 110f;
        public const float FontTitle = 78f;
        public const float FontLarge = 58f;
        public const float FontBody = 44f;
        public const float FontSmall = 34f;
        public const float ButtonHeight = 150f;
        public const float RoundButton = 150f;
        public const float Spacing = 32f;

        public static Color Darken(Color c, float k) => new Color(c.r * k, c.g * k, c.b * k, c.a);
        public static Color Lighten(Color c, float k) => Color.Lerp(c, Color.white, k);
    }
}

