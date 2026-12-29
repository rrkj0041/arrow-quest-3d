using System;
using ArrowQuest.Data;
using UnityEngine;

namespace ArrowQuest.Visuals
{
    /// <summary>
    /// "Slinqo Sample" look: a deep-coloured board with glowing neon arrows, a bright layered
    /// sky and richer popups. The board/arrow/background look is applied to levels 1 to 3 only;
    /// every other level keeps the classic look so the two can be compared in the same build.
    /// Start the player with <c>-classicLook</c> to switch the sample look off completely.
    /// All art is generated in code (original, no outside assets).
    /// </summary>
    public static class SampleLook
    {
        public const int LastSampleLevel = 3;

        /// <summary>True only in the separate "Slinqo Sample" app (scripting define SLINQO_SAMPLE).</summary>
#if SLINQO_SAMPLE
        public const bool IsSampleBuild = true;
#else
        public const bool IsSampleBuild = false;
#endif

        /// <summary>True while a normal numbered level is loading (not daily, weekly or Time Attack boards).</summary>
        public static bool PlainLevel;

        private static WorldData _theme;
        private static WorldData _themeFrom;

        /// <summary>Cached sample theme made from <paramref name="baseTheme"/>.</summary>
        public static WorldData ThemeFor(WorldData baseTheme)
        {
            if (_theme == null || _themeFrom != baseTheme) { _theme = Theme(baseTheme); _themeFrom = baseTheme; }
            return _theme;
        }

        private static bool _checked, _enabled = true;

        public static bool Enabled
        {
            get
            {
                if (!_checked)
                {
                    _checked = true;
                    foreach (string a in Environment.GetCommandLineArgs())
                        if (a == "-classicLook") _enabled = false;
                }
                return _enabled;
            }
        }

        /// <summary>0 = solid board, 1 = clear (no panel), 2 = light glass panel. Set with -boardMode clear|glass.</summary>
        public static int BoardMode
        {
            get
            {
                if (_bm < 0)
                {
                    _bm = 1; // the open blue look is the look of every build (-boardMode solid|glass for tests)
                    string[] a = Environment.GetCommandLineArgs();
                    for (int i = 0; i < a.Length - 1; i++)
                        if (a[i] == "-boardMode") _bm = a[i + 1] == "clear" ? 1 : a[i + 1] == "glass" ? 2 : 0;
                }
                return _bm;
            }
        }
        private static int _bm = -1;
        /// <summary>Open-board look with the simple cream HUD (small pills, three boosters).</summary>
        public static bool Simple => Enabled && BoardMode == 1;
        public static float CellAlpha => BoardMode == 1 ? 0.30f : BoardMode == 2 ? 0.55f : 1f;

        public static bool IsSampleLevel(int level) => Enabled && level >= 1 && (BoardMode != 0 || level <= LastSampleLevel);

        // Deep board
        public static readonly Color BoardTop = new Color(0.13f, 0.10f, 0.40f);
        public static readonly Color BoardSide = new Color(0.30f, 0.16f, 0.68f);
        public static readonly Color BoardRim = new Color(0.25f, 0.85f, 1f);
        public static readonly Color Cell = new Color(0.30f, 0.25f, 0.78f);
        public static readonly Color Dot = new Color(0.45f, 0.85f, 1f);

        /// <summary>Glowing arrow colours (bright and saturated so they pop on the deep board).</summary>
        public static uint[] Neon => BoardMode == 1 ? CoolNeon : NeonWarm;
        private static readonly uint[] NeonWarm =
        {
            0x00E5FF, 0xFF3DCB, 0xB6FF3D, 0xFFD21F, 0xFF7A1A, 0x6C8CFF, 0x2BFFB0, 0xFF5577
        };
        /// <summary>Open-board palette: cool light blues with a few warm accents, readable on a deep blue backdrop.</summary>
        private static readonly uint[] CoolNeon =
        {
            0xCDE9F7, 0xA3CFEC, 0x84BBEA, 0xB4E0E8, 0xC9D8F6, 0x93B4F0, 0xDCEFF8, 0x7FC4E0
        };

        private static Texture2D _backdrop;

        /// <summary>
        /// Painted portrait backdrop (screen-sized): bright sky, soft clouds, snowy peaks and snow hills with
        /// small pines. Scenery hugs the left and right edges and the top and bottom strips, so the board in
        /// the middle stays clear.
        /// </summary>
        public static Texture2D Backdrop()
        {
            if (_backdrop != null) return _backdrop;
            const int W = 360, H = 720;
            var px = new Color32[W * H];
            var rng = new System.Random(2026);
            // Cloud blobs: x, y, radius (in uv), alpha
            var clouds = new System.Collections.Generic.List<Vector4>();
            for (int i = 0; i < 16; i++)
                clouds.Add(new Vector4((float)rng.NextDouble(), 0.62f + (float)rng.NextDouble() * 0.36f, 0.05f + (float)rng.NextDouble() * 0.06f, 0.55f + (float)rng.NextDouble() * 0.4f));
            for (int j = 0; j < H; j++)
            {
                float v = j / (float)(H - 1);
                for (int i = 0; i < W; i++)
                {
                    float u = i / (float)(W - 1);
                    // sky gradient
                    Color c = v > 0.5f ? Color.Lerp(new Color(0.62f, 0.86f, 1f), new Color(0.10f, 0.42f, 1f), (v - 0.5f) / 0.5f)
                                       : Color.Lerp(new Color(0.90f, 0.97f, 1f), new Color(0.62f, 0.86f, 1f), v / 0.5f);
                    // clouds (two soft layers)
                    float cl = 0f;
                    foreach (Vector4 b in clouds)
                    {
                        float dx = (u - b.x) * 0.62f, dy = (v - b.y) * 1.05f;
                        float d = Mathf.Sqrt(dx * dx + dy * dy * 1.9f) / b.z;
                        cl = Mathf.Max(cl, Mathf.Clamp01(1.25f - d) * b.w);
                    }
                    c = Color.Lerp(c, Color.white, Mathf.Clamp01(cl));
                    // far peaks (lavender with white caps), tall at the edges, low in the middle
                    float edge = Mathf.Pow(Mathf.Abs(u - 0.5f) * 2f, 1.6f);
                    float ridge = 0.36f + 0.06f * Mathf.Sin(u * 17f) + 0.035f * Mathf.Sin(u * 41f + 1f);
                    float peak = ridge + 0.20f * edge * (0.55f + 0.45f * Mathf.Abs(Mathf.Sin(u * 9f + 0.6f))) + 0.05f * Mathf.Abs(Mathf.Sin(u * 6f));
                    if (v < peak)
                    {
                        float k = (peak - v) / peak;
                        Color rock = Color.Lerp(new Color(0.56f, 0.60f, 0.92f), new Color(0.38f, 0.42f, 0.80f), k);
                        float cap = Mathf.Clamp01((v - (peak - 0.10f)) / 0.03f) ;
                        c = Color.Lerp(rock, Color.white, cap * 0.95f + (Mathf.Sin(u * 53f + v * 9f) > 0.55f ? 0.15f : 0f));
                    }
                    // near snow hills with a soft blue shade
                    float hill = 0.20f + 0.035f * Mathf.Sin(u * 7f + 2f) + 0.02f * Mathf.Sin(u * 19f) + 0.06f * edge;
                    if (v < hill)
                    {
                        float k = Mathf.Clamp01((hill - v) / 0.08f);
                        c = Color.Lerp(Color.white, new Color(0.84f, 0.92f, 1f), k);
                    }
                    px[j * W + i] = c;
                }
            }
            // little pines along the hills, near the edges only
            for (int t = 0; t < 26; t++)
            {
                float u = (t % 2 == 0) ? (float)rng.NextDouble() * 0.2f : 0.8f + (float)rng.NextDouble() * 0.2f;
                float baseV = 0.04f + (float)rng.NextDouble() * 0.14f;
                float h = 0.08f + (float)rng.NextDouble() * 0.07f;
                for (int j = 0; j < H; j++)
                {
                    float v = j / (float)(H - 1);
                    if (v < baseV || v > baseV + h) continue;
                    float w = (1f - (v - baseV) / h) * h * 0.34f * (W / (float)H) * 1.7f;
                    int i0 = Mathf.Max(0, (int)((u - w) * W)), i1 = Mathf.Min(W - 1, (int)((u + w) * W));
                    for (int i = i0; i <= i1; i++)
                    {
                        float tier = Mathf.Repeat((v - baseV) / h * 4f, 1f); // snowy tips on each tier
                        px[j * W + i] = tier > 0.62f ? new Color32(236, 247, 255, 255) : new Color32(24, 120, 108, 255);
                    }
                }
            }
            _backdrop = new Texture2D(W, H, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, name = "SampleBackdrop" };
            _backdrop.SetPixels32(px);
            _backdrop.Apply(false, true);
            return _backdrop;
        }

        /// <summary>Bright layered sky + snow scenery for the sample levels (made from a copy of the area theme).</summary>
        public static WorldData Theme(WorldData baseTheme)
        {
            WorldData w = UnityEngine.Object.Instantiate(baseTheme);
            w.name = baseTheme.name;
            w.SkyTop = new Color(0.12f, 0.44f, 1f);
            w.SkyHorizon = new Color(0.86f, 0.96f, 1f);
            w.FogColor = new Color(0.86f, 0.95f, 1f);
            w.FogStart = 55f; w.FogEnd = 190f;
            w.SunColor = new Color(1f, 0.98f, 0.92f);
            w.SunIntensity = 1.15f;
            w.AmbientSky = new Color(0.85f, 0.92f, 1f);
            w.AmbientGround = new Color(0.62f, 0.7f, 0.9f);
            w.Ground = new Color(0.97f, 0.99f, 1f);
            w.MountainRock = new Color(0.50f, 0.58f, 0.85f);
            w.MountainCap = Color.white;
            w.SnowLine = 0.45f;
            w.MountainScale = 1.25f;
            w.Foliage = new Color(0.12f, 0.55f, 0.42f);
            w.Water = new Color(0.55f, 0.82f, 1f);
            w.Clouds = true;
            w.Snowfall = true;
            w.BoardTop = BoardTop; w.BoardSide = BoardSide; w.CellDark = Cell;
            return w;
        }
    }
}
