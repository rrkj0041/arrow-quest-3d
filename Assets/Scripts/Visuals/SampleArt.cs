using UnityEngine;

namespace ArrowQuest.Visuals
{
    /// <summary>
    /// Code-painted art for the sample look (original, no outside assets): a smooth layered
    /// winter backdrop, the board face and the soft round cell tiles. All edges are anti-aliased.
    /// </summary>
    public static class SampleArt
    {
        private static float S(float a, float b, float x)
        {
            float t = Mathf.Clamp01((x - a) / (b - a));
            return t * t * (3f - 2f * t);
        }

        private static Color32 To32(Color c) => new Color32((byte)(Mathf.Clamp01(c.r) * 255f), (byte)(Mathf.Clamp01(c.g) * 255f), (byte)(Mathf.Clamp01(c.b) * 255f), 255);

        private static float Fbm(float x, float y, float seed, int oct)
        {
            float a = 0.5f, f = 1f, sum = 0f, norm = 0f;
            for (int i = 0; i < oct; i++)
            {
                sum += a * Mathf.PerlinNoise(x * f + seed, y * f + seed * 0.7f);
                norm += a; a *= 0.5f; f *= 2.03f;
            }
            return sum / norm;
        }

        // ------------------------------------------------------------------ Backdrop
        private static Texture2D _backdrop;

        public static Texture2D Backdrop()
        {
            if (_backdrop != null) return _backdrop;
            string[] args = System.Environment.GetCommandLineArgs();
            for (int a = 0; a < args.Length - 1; a++)
                if (args[a] == "-backdropImage" && System.IO.File.Exists(args[a + 1]))
                {
                    _backdrop = new Texture2D(2, 2, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, name = "BackdropImage" };
                    ImageConversion.LoadImage(_backdrop, System.IO.File.ReadAllBytes(args[a + 1]), false);
                    return _backdrop;
                }
            if (SampleLook.BoardMode == 1)
            {
                Texture2D blue = Resources.Load<Texture2D>("ArrowQuest/blue_backdrop");
                if (blue != null) { _backdrop = blue; return _backdrop; }
            }
            const int W = 540, H = 1080;
            float aspect = W / (float)H;
            var px = new Color32[W * H];

            // Per-column ridge lines (far and near mountain layers) with a slope for shading.
            var farH = new float[W]; var nearH = new float[W]; var hillH = new float[W];
            for (int i = 0; i < W; i++)
            {
                float u = i / (float)(W - 1);
                float edge = Mathf.Pow(Mathf.Abs(u - 0.5f) * 2f, 1.4f);
                farH[i] = 0.585f + 0.10f * (Fbm(u * 3.2f, 3.1f, 11f, 5) - 0.5f) * 2f + 0.17f * edge * (0.65f + 0.7f * Fbm(u * 5f, 1f, 4f, 3));
                nearH[i] = 0.50f + 0.11f * (Fbm(u * 2.4f, 7.7f, 29f, 5) - 0.5f) * 2f + 0.22f * edge * (0.6f + 0.8f * Fbm(u * 4f, 2f, 9f, 3));
                hillH[i] = 0.155f + 0.03f * Mathf.Sin(u * 6.3f + 1.2f) + 0.012f * Mathf.Sin(u * 17f) + 0.075f * edge;
            }

            Color skyTop = new Color(0.07f, 0.33f, 0.93f), skyMid = new Color(0.36f, 0.70f, 1f), skyLow = new Color(0.86f, 0.95f, 1f);
            for (int j = 0; j < H; j++)
            {
                float v = j / (float)(H - 1);
                for (int i = 0; i < W; i++)
                {
                    float u = i / (float)(W - 1);
                    Color c = v > 0.5f ? Color.Lerp(skyMid, skyTop, S(0.5f, 1f, v)) : Color.Lerp(skyLow, skyMid, S(0.2f, 0.5f, v));

                    // soft sun glow
                    float sd = Mathf.Sqrt(((u - 0.80f) * aspect) * ((u - 0.80f) * aspect) + (v - 0.90f) * (v - 0.90f));
                    c += new Color(1f, 0.93f, 0.7f) * (0.32f * Mathf.Exp(-sd * sd * 160f) + 0.10f * Mathf.Exp(-sd * 5f));

                    // clouds: soft noise, lit from above (bright tops, bluish bellies)
                    float band = S(0.58f, 0.70f, v) * (1f - S(0.97f, 1.0f, v));
                    float cx = u * 3.0f, cy = v * 6.0f;
                    float d0 = Fbm(cx, cy, 3f, 5) - 0.48f;
                    float d1 = Fbm(cx, cy + 0.07f, 3f, 5) - 0.48f;
                    float dens = S(0.0f, 0.16f, d0) * band;
                    if (dens > 0.002f)
                    {
                        float lit = Mathf.Clamp01(0.55f + (d0 - d1) * 9f);
                        Color cloud = Color.Lerp(new Color(0.70f, 0.82f, 1f), Color.white, lit);
                        c = Color.Lerp(c, cloud, dens * 0.95f);
                    }

                    // far mountains (hazy), then near mountains, each with lit and shaded faces and snow caps
                    int ii = Mathf.Clamp(i, 1, W - 2);
                    c = Mountain(c, u, v, farH[ii], (farH[ii + 1] - farH[ii - 1]), new Color(0.70f, 0.76f, 0.98f), new Color(0.55f, 0.62f, 0.92f), 0.14f, 0.35f, 5f);
                    c = Mountain(c, u, v, nearH[ii], (nearH[ii + 1] - nearH[ii - 1]), new Color(0.50f, 0.56f, 0.90f), new Color(0.33f, 0.38f, 0.78f), 0.17f, 0.0f, 9f);

                    // low mist at the mountain feet
                    float mist = Mathf.Exp(-Mathf.Pow((v - 0.40f) * 11f, 2f)) * 0.55f * (0.6f + 0.4f * Fbm(u * 5f, v * 12f, 21f, 3));
                    c = Color.Lerp(c, new Color(0.92f, 0.97f, 1f), mist);

                    // snow hills
                    float cov = S(-0.0035f, 0.0035f, hillH[i] - v);
                    if (cov > 0f)
                    {
                        float depth = Mathf.Clamp01((hillH[i] - v) / 0.10f);
                        Color snow = Color.Lerp(Color.white, new Color(0.78f, 0.88f, 1f), depth);
                        float rim = 1f - S(0f, 0.012f, hillH[i] - v);
                        snow = Color.Lerp(snow, Color.white, rim * 0.8f);
                        c = Color.Lerp(c, snow, cov);
                    }
                    px[j * W + i] = To32(c);
                }
            }

            // pines near the left and right edges, planted on the hills
            var rng = new System.Random(77);
            for (int t = 0; t < 22; t++)
            {
                bool left = t % 2 == 0;
                float u = left ? 0.005f + (float)rng.NextDouble() * 0.20f : 0.795f + (float)rng.NextDouble() * 0.2f;
                float h = 0.07f + (float)rng.NextDouble() * 0.08f;
                float by = hillH[Mathf.Clamp((int)(u * (W - 1)), 0, W - 1)] - 0.012f - (float)rng.NextDouble() * 0.03f;
                DrawPine(px, W, H, u, by, h, (float)rng.NextDouble());
            }

            _backdrop = new Texture2D(W, H, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, anisoLevel = 2, name = "SampleBackdrop2" };
            _backdrop.SetPixels32(px);
            _backdrop.Apply(true, true);
            return _backdrop;
        }

        private static Color Mountain(Color under, float u, float v, float h, float slope, Color lit, Color shade, float snowDepth, float haze, float snowFreq)
        {
            float cov = S(-0.0030f, 0.0030f, h - v);
            if (cov <= 0f) return under;
            float depth = (h - v);
            // faces: slope decides which side is lit (light from the upper left)
            float face = Mathf.Clamp01(0.5f - slope * 60f);
            Color rock = Color.Lerp(shade, lit, face);
            rock = Color.Lerp(rock, shade, Mathf.Clamp01(depth * 2.2f) * 0.55f);
            // snow: top band whose lower edge is ragged
            float ragged = snowDepth * (0.55f + 0.9f * Mathf.PerlinNoise(u * snowFreq * 9f, v * 3f + 5f));
            float snow = 1f - S(ragged * 0.55f, ragged, depth);
            Color snowCol = Color.Lerp(new Color(0.80f, 0.88f, 1f), Color.white, face);
            Color col = Color.Lerp(rock, snowCol, snow);
            col = Color.Lerp(col, new Color(0.85f, 0.92f, 1f), haze * Mathf.Clamp01(depth * 3f));
            return Color.Lerp(under, col, cov);
        }

        private static void DrawPine(Color32[] px, int W, int H, float u, float baseV, float h, float seed)
        {
            float aspect = W / (float)H;
            float halfW0 = h * 0.30f;                // widest tier half width (in v units)
            int tiers = 4;
            int j0 = Mathf.Max(0, (int)((baseV - 0.01f) * H)), j1 = Mathf.Min(H - 1, (int)((baseV + h + 0.01f) * H));
            int i0 = Mathf.Max(0, (int)((u - halfW0 / aspect * 1.3f) * W)), i1 = Mathf.Min(W - 1, (int)((u + halfW0 / aspect * 1.3f) * W));
            for (int j = j0; j <= j1; j++)
            {
                float v = j / (float)(H - 1);
                float y = (v - baseV) / h;               // 0 trunk base .. 1 top
                for (int i = i0; i <= i1; i++)
                {
                    float dx = ((i / (float)(W - 1)) - u) * aspect / h;   // in tree-height units
                    float cov = 0f; bool snowy = false; float shade = 0f;
                    // trunk
                    if (y > 0f && y < 0.16f) cov = S(0.028f, 0.022f, Mathf.Abs(dx)) ;
                    Color col = new Color(0.36f, 0.22f, 0.14f);
                    for (int k = 0; k < tiers; k++)
                    {
                        float y0 = 0.10f + k * 0.20f, y1 = y0 + 0.36f;      // tier spans y0..y1 with apex at y1
                        if (y < y0 || y > y1 + 0.01f) continue;
                        float t = (y1 - y) / (y1 - y0);                     // 0 apex .. 1 bottom
                        float hw = (0.30f - k * 0.045f) * t;
                        float c = S(hw + 0.012f, hw - 0.012f, Mathf.Abs(dx));
                        if (c > cov)
                        {
                            cov = c;
                            col = Color.Lerp(new Color(0.10f, 0.45f, 0.40f), new Color(0.05f, 0.28f, 0.30f), Mathf.Clamp01(t * 0.9f + (dx > 0 ? 0.25f : 0f)));
                            snowy = t < 0.55f && dx < hw * 0.35f;
                            shade = t;
                        }
                    }
                    if (cov <= 0.001f) continue;
                    if (snowy) col = Color.Lerp(col, new Color(0.95f, 0.98f, 1f), 0.9f - shade * 0.5f);
                    Color32 old = px[j * W + i];
                    Color o = new Color(old.r / 255f, old.g / 255f, old.b / 255f);
                    px[j * W + i] = To32(Color.Lerp(o, col, cov));
                }
            }
        }

        // ------------------------------------------------------------------ Board
        private static Texture2D _face;

        /// <summary>Deep board surface: lighter in the middle, darker rim, faint star dust.</summary>
        public static Texture2D BoardFace()
        {
            if (_face != null) return _face;
            const int N = 512;
            var px = new Color32[N * N];
            for (int j = 0; j < N; j++)
                for (int i = 0; i < N; i++)
                {
                    float u = i / (float)(N - 1) * 2f - 1f, v = j / (float)(N - 1) * 2f - 1f;
                    float r = Mathf.Sqrt(u * u + v * v);
                    Color c = Color.Lerp(new Color(0.22f, 0.17f, 0.62f), new Color(0.08f, 0.06f, 0.30f), S(0.1f, 1.25f, r));
                    float n = Mathf.PerlinNoise(i * 0.02f, j * 0.02f);
                    c += new Color(0.05f, 0.03f, 0.10f) * (n - 0.5f);
                    // star dust
                    float h = Mathf.Sin(i * 12.9898f + j * 78.233f) * 43758.5453f; h -= Mathf.Floor(h);
                    if (h > 0.9965f) c += new Color(0.45f, 0.55f, 0.8f) * ((h - 0.9965f) / 0.0035f);
                    // inner cyan edge glow
                    float e = Mathf.Max(Mathf.Abs(u), Mathf.Abs(v));
                    c += new Color(0.10f, 0.45f, 0.65f) * S(0.86f, 1f, e) * 0.55f;
                    px[j * N + i] = To32(c);
                }
            _face = new Texture2D(N, N, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, anisoLevel = 4, name = "SampleBoardFace" };
            _face.SetPixels32(px);
            _face.Apply(true, true);
            return _face;
        }

        /// <summary>Rounded, softly lit tile with a thin bright edge, one per board cell (alpha outside the tile).</summary>
        public static void PaintCell(Color32[] cols, int size, int ox, int oy, int px, bool dot)
        {
            float half = px * 0.5f, rad = px * 0.24f, inset = px * 0.07f;
            if (SampleLook.Simple)
            {
                // Reference look: no tiles, only a small dot per cell.
                for (int y = 0; y < px; y++)
                    for (int x = 0; x < px; x++)
                    {
                        float dd = Mathf.Sqrt((x + 0.5f - half) * (x + 0.5f - half) + (y + 0.5f - half) * (y + 0.5f - half));
                        float dotA = 1f - S(px * 0.045f, px * 0.075f, dd);
                        if (dotA <= 0f) continue;
                        cols[(oy + y) * size + ox + x] = new Color32(178, 238, 255, (byte)(dotA * 215f));
                    }
                return;
            }
            for (int y = 0; y < px; y++)
                for (int x = 0; x < px; x++)
                {
                    float dx = Mathf.Abs(x + 0.5f - half) - (half - inset - rad);
                    float dy = Mathf.Abs(y + 0.5f - half) - (half - inset - rad);
                    float d = Mathf.Sqrt(Mathf.Max(dx, 0f) * Mathf.Max(dx, 0f) + Mathf.Max(dy, 0f) * Mathf.Max(dy, 0f)) + Mathf.Min(Mathf.Max(dx, dy), 0f) - rad;
                    float a = 1f - S(-0.8f, 0.8f, d);
                    if (a <= 0f) continue;
                    float k = 1f - (y / (float)px);                 // brighter toward the top of the tile (texture y grows upward)
                    k = 1f - k;
                    Color c = Color.Lerp(new Color(0.20f, 0.17f, 0.62f), new Color(0.34f, 0.29f, 0.86f), k * 0.9f);
                    float edge = S(-px * 0.07f, 0f, d);             // bright thin edge
                    c = Color.Lerp(c, new Color(0.55f, 0.85f, 1f), edge * 0.55f);
                    if (dot)
                    {
                        float dd = Mathf.Sqrt((x + 0.5f - half) * (x + 0.5f - half) + (y + 0.5f - half) * (y + 0.5f - half));
                        float dotA = 1f - S(px * 0.055f, px * 0.09f, dd);
                        c = Color.Lerp(c, new Color(0.70f, 0.95f, 1f), dotA);
                    }
                    cols[(oy + y) * size + ox + x] = new Color32((byte)(c.r * 255), (byte)(c.g * 255), (byte)(c.b * 255), (byte)(a * 235f * SampleLook.CellAlpha));
                }
        }
    }
}
