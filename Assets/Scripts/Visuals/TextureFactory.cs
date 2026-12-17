using System;
using System.Collections.Generic;
using UnityEngine;

namespace ArrowQuest.Visuals
{
    /// <summary>
    /// Anti-aliased signed-distance rasterizer used to draw every UI sprite and icon at
    /// runtime (rounded panels, coins, stars, gear, undo arrow...). No image files are
    /// needed, so all art is original and resolution independent.
    /// Coordinates are in pixels with the origin at the bottom-left.
    /// </summary>
    public sealed class SdfCanvas
    {
        /// <summary>Pixels per logical unit. Art is authored on a small logical grid and rendered
        /// this many times larger, so UI and effects stay crisp on big / high-DPI screens.</summary>
        public static int Scale = 2;

        public readonly int Width;   // logical size (drawing coordinates)
        public readonly int Height;
        private readonly int _pw, _ph; // real pixel size
        private readonly int _s;
        private readonly Color[] _pixels;

        /// <summary>Raw pixels (row-major from the bottom), e.g. for tooling and tests.</summary>
        public Color[] Pixels => _pixels;

        public SdfCanvas(int width, int height)
        {
            Width = width;
            Height = height;
            _s = Mathf.Max(1, Scale);
            _pw = width * _s;
            _ph = height * _s;
            _pixels = new Color[_pw * _ph];
            for (int i = 0; i < _pixels.Length; i++) _pixels[i] = new Color(1f, 1f, 1f, 0f);
        }

        /// <summary>Composites a shape given its signed distance function (negative inside).</summary>
        public void Draw(Func<float, float, float> sdf, Color color, bool erase = false, float softness = 1f)
        {
            float inv = 1f / _s;
            // Softness is in logical pixels; the anti-aliasing edge stays one real pixel wide.
            float soft = softness <= 1f ? inv : softness;
            for (int y = 0; y < _ph; y++)
            {
                for (int x = 0; x < _pw; x++)
                {
                    float d = sdf((x + 0.5f) * inv, (y + 0.5f) * inv);
                    float cover = Mathf.Clamp01(0.5f - d / soft);
                    if (cover <= 0f) continue;
                    int i = y * _pw + x;
                    Color dst = _pixels[i];
                    if (erase)
                    {
                        dst.a *= 1f - cover;
                        _pixels[i] = dst;
                        continue;
                    }
                    float a = color.a * cover;
                    float outA = a + dst.a * (1f - a);
                    if (outA > 0f)
                    {
                        Color rgb = (new Color(color.r, color.g, color.b) * a + new Color(dst.r, dst.g, dst.b) * dst.a * (1f - a)) / outA;
                        _pixels[i] = new Color(rgb.r, rgb.g, rgb.b, outA);
                    }
                }
            }
        }

        /// <summary>Applies a vertical gradient tint to everything drawn so far (keeps alpha).</summary>
        public void TintVertical(Color bottom, Color top)
        {
            for (int y = 0; y < _ph; y++)
            {
                Color t = Color.Lerp(bottom, top, y / (float)(_ph - 1));
                for (int x = 0; x < _pw; x++)
                {
                    int i = y * _pw + x;
                    Color c = _pixels[i];
                    _pixels[i] = new Color(c.r * t.r, c.g * t.g, c.b * t.b, c.a);
                }
            }
        }

        public Texture2D ToTexture(string name, bool mipmaps = true)
        {
            var tex = new Texture2D(_pw, _ph, TextureFormat.RGBA32, mipmaps)
            {
                name = name,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = mipmaps ? FilterMode.Trilinear : FilterMode.Bilinear,
                anisoLevel = 2
            };
            tex.SetPixels(_pixels);
            tex.Apply(mipmaps, true);
            return tex;
        }

        // ---------------------------------------------------------------- SDF primitives
        public static float Circle(float px, float py, float cx, float cy, float r) =>
            Mathf.Sqrt((px - cx) * (px - cx) + (py - cy) * (py - cy)) - r;

        public static float Ring(float px, float py, float cx, float cy, float r, float thickness) =>
            Mathf.Abs(Circle(px, py, cx, cy, r)) - thickness * 0.5f;

        public static float RoundedBox(float px, float py, float cx, float cy, float hw, float hh, float radius)
        {
            float qx = Mathf.Abs(px - cx) - hw + radius;
            float qy = Mathf.Abs(py - cy) - hh + radius;
            float outside = Mathf.Sqrt(Mathf.Max(qx, 0f) * Mathf.Max(qx, 0f) + Mathf.Max(qy, 0f) * Mathf.Max(qy, 0f));
            return outside + Mathf.Min(Mathf.Max(qx, qy), 0f) - radius;
        }

        public static float Segment(float px, float py, float ax, float ay, float bx, float by, float thickness)
        {
            float pax = px - ax, pay = py - ay, bax = bx - ax, bay = by - ay;
            float h = Mathf.Clamp01((pax * bax + pay * bay) / (bax * bax + bay * bay));
            float dx = pax - bax * h, dy = pay - bay * h;
            return Mathf.Sqrt(dx * dx + dy * dy) - thickness * 0.5f;
        }

        /// <summary>Arc of a ring between two angles (degrees, counter-clockwise from +X).</summary>
        public static float Arc(float px, float py, float cx, float cy, float r, float thickness, float fromDeg, float toDeg)
        {
            float ang = Mathf.Atan2(py - cy, px - cx) * Mathf.Rad2Deg;
            float span = Mathf.Repeat(toDeg - fromDeg, 360f);
            float rel = Mathf.Repeat(ang - fromDeg, 360f);
            if (rel <= span) return Ring(px, py, cx, cy, r, thickness);
            // Distance to the nearest end cap.
            float a0 = fromDeg * Mathf.Deg2Rad, a1 = toDeg * Mathf.Deg2Rad;
            float d0 = Circle(px, py, cx + Mathf.Cos(a0) * r, cy + Mathf.Sin(a0) * r, thickness * 0.5f);
            float d1 = Circle(px, py, cx + Mathf.Cos(a1) * r, cy + Mathf.Sin(a1) * r, thickness * 0.5f);
            return Mathf.Min(d0, d1);
        }

        /// <summary>Signed distance to a simple polygon (even-odd inside test).</summary>
        public static float Polygon(float px, float py, Vector2[] pts)
        {
            float d = float.MaxValue;
            bool inside = false;
            for (int i = 0, j = pts.Length - 1; i < pts.Length; j = i++)
            {
                Vector2 a = pts[j], b = pts[i];
                float ex = b.x - a.x, ey = b.y - a.y;
                float wx = px - a.x, wy = py - a.y;
                float h = Mathf.Clamp01((wx * ex + wy * ey) / (ex * ex + ey * ey));
                float dx = wx - ex * h, dy = wy - ey * h;
                d = Mathf.Min(d, dx * dx + dy * dy);
                if ((a.y > py) != (b.y > py) && px < (b.x - a.x) * (py - a.y) / (b.y - a.y) + a.x) inside = !inside;
            }
            float dist = Mathf.Sqrt(d);
            return inside ? -dist : dist;
        }

        public static Vector2[] StarPoints(float cx, float cy, float outer, float inner, int points = 5, float rotationDeg = 90f)
        {
            var pts = new Vector2[points * 2];
            for (int i = 0; i < points * 2; i++)
            {
                float r = i % 2 == 0 ? outer : inner;
                float a = (rotationDeg + i * 180f / points) * Mathf.Deg2Rad;
                pts[i] = new Vector2(cx + Mathf.Cos(a) * r, cy + Mathf.Sin(a) * r);
            }
            return pts;
        }

        public static Vector2[] RegularPolygon(float cx, float cy, float r, int sides, float rotationDeg)
        {
            var pts = new Vector2[sides];
            for (int i = 0; i < sides; i++)
            {
                float a = (rotationDeg + i * 360f / sides) * Mathf.Deg2Rad;
                pts[i] = new Vector2(cx + Mathf.Cos(a) * r, cy + Mathf.Sin(a) * r);
            }
            return pts;
        }
    }

    /// <summary>Lazily generated, cached textures and sprites shared by 3D effects and UI.</summary>
    public static class TextureFactory
    {
        private static readonly Dictionary<string, Texture2D> Textures = new Dictionary<string, Texture2D>();
        private static readonly Dictionary<string, Sprite> Sprites = new Dictionary<string, Sprite>();

        private static Texture2D Get(string key, Func<Texture2D> create)
        {
            if (Textures.TryGetValue(key, out Texture2D t) && t != null) return t;
            t = create();
            Textures[key] = t;
            return t;
        }

        public static Sprite ToSprite(Texture2D tex, Vector4 border = default, float pixelsPerUnit = 100f)
        {
            string key = tex.name + border;
            if (Sprites.TryGetValue(key, out Sprite s) && s != null) return s;
            // Textures are rendered SdfCanvas.Scale times larger: keep borders and the
            // reference pixel density in logical units so layouts look the same, only sharper.
            float k = SdfCanvas.Scale;
            s = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), pixelsPerUnit * k, 0, SpriteMeshType.FullRect, border * k);
            s.name = tex.name;
            Sprites[key] = s;
            return s;
        }

        // ---------------------------------------------------------------- Effects
        public static Texture2D SoftDot => Get("softdot", () =>
        {
            var c = new SdfCanvas(64, 64);
            c.Draw((x, y) => SdfCanvas.Circle(x, y, 32, 32, 6f), Color.white, softness: 26f);
            return c.ToTexture("SoftDot");
        });

        public static Texture2D Sparkle => Get("sparkle", () =>
        {
            var c = new SdfCanvas(64, 64);
            c.Draw((x, y) => SdfCanvas.Circle(x, y, 32, 32, 4f), Color.white, softness: 16f);
            Vector2[] star = SdfCanvas.StarPoints(32, 32, 30, 5, 4, 90f);
            c.Draw((x, y) => SdfCanvas.Polygon(x, y, star), Color.white, softness: 2f);
            return c.ToTexture("Sparkle");
        });

        public static Texture2D Confetti => Get("confetti", () =>
        {
            var c = new SdfCanvas(32, 32);
            c.Draw((x, y) => SdfCanvas.RoundedBox(x, y, 16, 16, 12, 7, 3), Color.white);
            return c.ToTexture("Confetti");
        });

        /// <summary>Soft glowing ring used under hinted arrows and map nodes.</summary>
        public static Texture2D GlowRing => Get("glowring", () =>
        {
            var c = new SdfCanvas(128, 128);
            c.Draw((x, y) => SdfCanvas.Ring(x, y, 64, 64, 46, 6), Color.white, softness: 18f);
            c.Draw((x, y) => SdfCanvas.Ring(x, y, 64, 64, 46, 3), Color.white);
            return c.ToTexture("GlowRing");
        });

        // ---------------------------------------------------------------- UI shapes
        /// <summary>White rounded rectangle, 9-sliceable.</summary>
        public static Sprite RoundedRect => ToSprite(Get("roundrect", () =>
        {
            var c = new SdfCanvas(128, 128);
            c.Draw((x, y) => SdfCanvas.RoundedBox(x, y, 64, 64, 63, 63, 48), Color.white);
            return c.ToTexture("RoundedRect");
        }), new Vector4(52, 52, 52, 52));

        /// <summary>Rounded rect with a darker bottom lip, for chunky "3D" buttons.</summary>
        public static Sprite ButtonShape => ToSprite(Get("button", () =>
        {
            var c = new SdfCanvas(128, 128);
            c.Draw((x, y) => SdfCanvas.RoundedBox(x, y, 64, 62, 63, 62, 44), new Color(0.62f, 0.62f, 0.62f));
            c.Draw((x, y) => SdfCanvas.RoundedBox(x, y, 64, 69, 63, 58, 44), Color.white);
            // Glossy highlight strip.
            c.Draw((x, y) => SdfCanvas.RoundedBox(x, y, 64, 104, 44, 9, 9), new Color(1f, 1f, 1f, 0.35f));
            return c.ToTexture("ButtonShape");
        }), new Vector4(50, 50, 50, 50));

        public static Sprite Circle => ToSprite(Get("circle", () =>
        {
            var c = new SdfCanvas(128, 128);
            c.Draw((x, y) => SdfCanvas.Circle(x, y, 64, 64, 62), Color.white);
            return c.ToTexture("Circle");
        }));

        public static Sprite CircleButton => ToSprite(Get("circlebtn", () =>
        {
            var c = new SdfCanvas(128, 128);
            c.Draw((x, y) => SdfCanvas.Circle(x, y, 64, 60, 60), new Color(0.6f, 0.6f, 0.6f));
            c.Draw((x, y) => SdfCanvas.Circle(x, y, 64, 67, 59), Color.white);
            c.Draw((x, y) => SdfCanvas.RoundedBox(x, y, 64, 104, 30, 8, 8), new Color(1f, 1f, 1f, 0.35f));
            return c.ToTexture("CircleButton");
        }));

        public static Sprite Glow => ToSprite(Get("uiglow", () =>
        {
            var c = new SdfCanvas(128, 128);
            c.Draw((x, y) => SdfCanvas.Circle(x, y, 64, 64, 4f), Color.white, softness: 110f);
            return c.ToTexture("UIGlow");
        }));

        /// <summary>Sunburst rays for the victory screen.</summary>
        public static Sprite Rays => ToSprite(Get("rays", () =>
        {
            int size = 256 * SdfCanvas.Scale;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { name = "Rays", wrapMode = TextureWrapMode.Clamp };
            var px = new Color[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dx = x - size / 2f, dy = y - size / 2f;
                    float r = Mathf.Sqrt(dx * dx + dy * dy) / (size / 2f);
                    float a = Mathf.Atan2(dy, dx);
                    float ray = Mathf.Clamp01(Mathf.Cos(a * 12f) * 3f - 1.2f);
                    float fade = Mathf.Clamp01(1f - r) * Mathf.Clamp01(r * 4f);
                    px[y * size + x] = new Color(1f, 1f, 1f, ray * fade * 0.9f);
                }
            tex.SetPixels(px);
            tex.Apply(false, true);
            return tex;
        }));

        public static Sprite StarSprite => ToSprite(Get("star", () =>
        {
            var c = new SdfCanvas(128, 128);
            Vector2[] outer = SdfCanvas.StarPoints(64, 60, 62, 30);
            Vector2[] inner = SdfCanvas.StarPoints(64, 60, 46, 22);
            c.Draw((x, y) => SdfCanvas.Polygon(x, y, outer) - 2f, new Color(0.85f, 0.45f, 0.05f));
            c.Draw((x, y) => SdfCanvas.Polygon(x, y, inner) - 2f, new Color(1f, 0.85f, 0.2f));
            c.Draw((x, y) => SdfCanvas.Circle(x, y, 52, 78, 7), new Color(1f, 1f, 1f, 0.7f));
            return c.ToTexture("Star");
        }));

        public static Sprite StarEmptySprite => ToSprite(Get("starEmpty", () =>
        {
            var c = new SdfCanvas(128, 128);
            Vector2[] outer = SdfCanvas.StarPoints(64, 60, 62, 30);
            Vector2[] inner = SdfCanvas.StarPoints(64, 60, 46, 22);
            c.Draw((x, y) => SdfCanvas.Polygon(x, y, outer) - 2f, new Color(0.22f, 0.16f, 0.42f));
            c.Draw((x, y) => SdfCanvas.Polygon(x, y, inner) - 2f, new Color(0.33f, 0.26f, 0.56f));
            return c.ToTexture("StarEmpty");
        }));

        public static Sprite CoinSprite => ToSprite(Get("coin", () =>
        {
            var c = new SdfCanvas(128, 128);
            c.Draw((x, y) => SdfCanvas.Circle(x, y, 64, 62, 60), new Color(0.85f, 0.5f, 0.05f));
            c.Draw((x, y) => SdfCanvas.Circle(x, y, 64, 66, 56), new Color(1f, 0.78f, 0.15f));
            c.Draw((x, y) => SdfCanvas.Ring(x, y, 64, 66, 42, 5), new Color(0.92f, 0.6f, 0.08f));
            Vector2[] arrow = ArrowOutline(64, 66, 28, 90f);
            c.Draw((x, y) => SdfCanvas.Polygon(x, y, arrow), new Color(1f, 0.93f, 0.55f));
            c.Draw((x, y) => SdfCanvas.Circle(x, y, 42, 92, 8), new Color(1f, 1f, 1f, 0.6f));
            return c.ToTexture("Coin");
        }));

        /// <summary>Original Arrow Quest emblem: a snowy mountain badge crossed by a bright arrow.</summary>
        public static Sprite Logo => ToSprite(Get("logo", () =>
        {
            var c = new SdfCanvas(256, 256);
            // Badge
            c.Draw((x, y) => SdfCanvas.Circle(x, y, 128, 122, 112), new Color(0.05f, 0.2f, 0.5f));
            c.Draw((x, y) => SdfCanvas.Circle(x, y, 128, 126, 102), new Color(0.32f, 0.68f, 1f));
            // Mountains with snow caps
            Vector2[] m1 = { new Vector2(40, 70), new Vector2(110, 190), new Vector2(180, 70) };
            Vector2[] m2 = { new Vector2(110, 70), new Vector2(170, 165), new Vector2(225, 70) };
            c.Draw((x, y) => Mathf.Max(SdfCanvas.Polygon(x, y, m2), SdfCanvas.Circle(x, y, 128, 126, 102)), new Color(0.18f, 0.38f, 0.72f));
            c.Draw((x, y) => Mathf.Max(SdfCanvas.Polygon(x, y, m1), SdfCanvas.Circle(x, y, 128, 126, 102)), new Color(0.12f, 0.3f, 0.62f));
            Vector2[] cap1 = { new Vector2(86, 150), new Vector2(110, 190), new Vector2(134, 150), new Vector2(118, 158), new Vector2(104, 146) };
            Vector2[] cap2 = { new Vector2(152, 136), new Vector2(170, 165), new Vector2(188, 136), new Vector2(172, 142) };
            c.Draw((x, y) => SdfCanvas.Polygon(x, y, cap1), Color.white);
            c.Draw((x, y) => SdfCanvas.Polygon(x, y, cap2), Color.white);
            // Ground snow
            c.Draw((x, y) => Mathf.Max(SdfCanvas.RoundedBox(x, y, 128, 52, 120, 26, 10), SdfCanvas.Circle(x, y, 128, 126, 102)), new Color(0.92f, 0.97f, 1f));
            // Big arrow
            Vector2[] arrow = ArrowOutline(132, 112, 92, 20f);
            c.Draw((x, y) => SdfCanvas.Polygon(x, y, arrow) - 7f, new Color(0.7f, 0.3f, 0.02f));
            c.Draw((x, y) => SdfCanvas.Polygon(x, y, arrow), new Color(1f, 0.78f, 0.15f));
            c.Draw((x, y) => SdfCanvas.Circle(x, y, 70, 190, 9), new Color(1f, 1f, 1f, 0.7f));
            return c.ToTexture("Logo");
        }));

        /// <summary>Arrow silhouette pointing at <paramref name="angleDeg"/> (0 = right, 90 = up).</summary>
        public static Vector2[] ArrowOutline(float cx, float cy, float s, float angleDeg)
        {
            float[] xs = { -1.0f, 0.15f, 0.15f, 1.0f, 0.15f, 0.15f, -1.0f };
            float[] ys = { 0.22f, 0.22f, 0.62f, 0f, -0.62f, -0.22f, -0.22f };
            float a = angleDeg * Mathf.Deg2Rad;
            float ca = Mathf.Cos(a), sa = Mathf.Sin(a);
            var pts = new Vector2[xs.Length];
            for (int i = 0; i < xs.Length; i++)
                pts[i] = new Vector2(cx + (xs[i] * ca - ys[i] * sa) * s, cy + (xs[i] * sa + ys[i] * ca) * s);
            return pts;
        }

        /// <summary>White arrow icon (tinted by Image.color) used in UI for direction hints.</summary>
        public static Sprite ArrowIcon(float angleDeg) => ToSprite(Get("arrowicon" + angleDeg, () =>
        {
            var c = new SdfCanvas(128, 128);
            Vector2[] arrow = ArrowOutline(64, 64, 54, angleDeg);
            c.Draw((x, y) => SdfCanvas.Polygon(x, y, arrow), Color.white);
            return c.ToTexture("ArrowIcon" + angleDeg);
        }));

        // ---------------------------------------------------------------- Icons (white, tinted by Image.color)
        public static Sprite Icon(string name)
        {
            return ToSprite(Get("icon_" + name, () =>
            {
                var c = new SdfCanvas(128, 128);
                DrawIcon(c, name);
                return c.ToTexture("Icon_" + name);
            }));
        }

        public static void DrawIcon(SdfCanvas c, string name)
        {
            Color w = Color.white;
            switch (name)
            {
                case "gear":
                    {
                        c.Draw((x, y) => SdfCanvas.Circle(x, y, 64, 64, 34), w);
                        for (int i = 0; i < 8; i++)
                        {
                            float a = i * 45f * Mathf.Deg2Rad;
                            float ex = 64 + Mathf.Cos(a) * 46, ey = 64 + Mathf.Sin(a) * 46;
                            c.Draw((x, y) => SdfCanvas.Segment(x, y, 64, 64, ex, ey, 18), w);
                        }
                        c.Draw((x, y) => SdfCanvas.Circle(x, y, 64, 64, 15), w, erase: true);
                        break;
                    }
                case "undo":
                    c.Draw((x, y) => SdfCanvas.Arc(x, y, 64, 56, 34, 14, -60f, 150f), w);
                    c.Draw((x, y) => SdfCanvas.Polygon(x, y, new[] { new Vector2(10, 84), new Vector2(48, 108), new Vector2(46, 60) }), w);
                    break;
                case "restart":
                    c.Draw((x, y) => SdfCanvas.Arc(x, y, 64, 64, 38, 14, 120f, 60f), w);
                    c.Draw((x, y) => SdfCanvas.Polygon(x, y, new[] { new Vector2(70, 118), new Vector2(104, 98), new Vector2(72, 76) }), w);
                    break;
                case "hint":
                    c.Draw((x, y) => SdfCanvas.Circle(x, y, 64, 76, 34), w);
                    c.Draw((x, y) => SdfCanvas.RoundedBox(x, y, 64, 36, 18, 14, 5), w);
                    c.Draw((x, y) => SdfCanvas.RoundedBox(x, y, 64, 16, 12, 5, 4), w);
                    c.Draw((x, y) => SdfCanvas.Arc(x, y, 64, 76, 20, 6, 100f, 170f), new Color(1f, 1f, 1f, 1f), erase: true);
                    break;
                case "lock":
                    c.Draw((x, y) => SdfCanvas.RoundedBox(x, y, 64, 46, 38, 30, 8), w);
                    c.Draw((x, y) => SdfCanvas.Arc(x, y, 64, 80, 24, 12, 0f, 180f), w);
                    c.Draw((x, y) => SdfCanvas.Segment(x, y, 40, 80, 40, 70, 12), w);
                    c.Draw((x, y) => SdfCanvas.Segment(x, y, 88, 80, 88, 70, 12), w);
                    c.Draw((x, y) => SdfCanvas.Circle(x, y, 64, 50, 8), w, erase: true);
                    break;
                case "music":
                    c.Draw((x, y) => SdfCanvas.Circle(x, y, 44, 32, 16), w);
                    c.Draw((x, y) => SdfCanvas.Circle(x, y, 92, 44, 16), w);
                    c.Draw((x, y) => SdfCanvas.Segment(x, y, 58, 32, 58, 104, 9), w);
                    c.Draw((x, y) => SdfCanvas.Segment(x, y, 106, 44, 106, 114, 9), w);
                    c.Draw((x, y) => SdfCanvas.Segment(x, y, 58, 104, 106, 114, 14), w);
                    break;
                case "sound":
                    c.Draw((x, y) => SdfCanvas.Polygon(x, y, new[] { new Vector2(16, 48), new Vector2(40, 48), new Vector2(70, 22), new Vector2(70, 106), new Vector2(40, 80), new Vector2(16, 80) }), w);
                    c.Draw((x, y) => SdfCanvas.Arc(x, y, 72, 64, 24, 9, -45f, 45f), w);
                    c.Draw((x, y) => SdfCanvas.Arc(x, y, 72, 64, 42, 9, -45f, 45f), w);
                    break;
                case "vibration":
                    c.Draw((x, y) => SdfCanvas.RoundedBox(x, y, 64, 64, 24, 42, 8), w);
                    c.Draw((x, y) => SdfCanvas.RoundedBox(x, y, 64, 64, 15, 31, 3), w, erase: true);
                    c.Draw((x, y) => SdfCanvas.Segment(x, y, 22, 44, 22, 84, 8), w);
                    c.Draw((x, y) => SdfCanvas.Segment(x, y, 106, 44, 106, 84, 8), w);
                    break;
                case "home":
                    c.Draw((x, y) => SdfCanvas.Polygon(x, y, new[] { new Vector2(64, 112), new Vector2(114, 66), new Vector2(14, 66) }), w);
                    c.Draw((x, y) => SdfCanvas.RoundedBox(x, y, 64, 44, 36, 30, 4), w);
                    c.Draw((x, y) => SdfCanvas.RoundedBox(x, y, 64, 30, 10, 16, 3), w, erase: true);
                    break;
                case "play":
                    c.Draw((x, y) => SdfCanvas.Polygon(x, y, new[] { new Vector2(38, 18), new Vector2(108, 64), new Vector2(38, 110) }) - 4f, w);
                    break;
                case "gift":
                    c.Draw((x, y) => SdfCanvas.RoundedBox(x, y, 64, 44, 42, 32, 6), w);
                    c.Draw((x, y) => SdfCanvas.RoundedBox(x, y, 64, 84, 50, 12, 5), w);
                    c.Draw((x, y) => SdfCanvas.Segment(x, y, 64, 12, 64, 96, 10), w, erase: true);
                    c.Draw((x, y) => SdfCanvas.Circle(x, y, 48, 106, 12), w);
                    c.Draw((x, y) => SdfCanvas.Circle(x, y, 80, 106, 12), w);
                    c.Draw((x, y) => SdfCanvas.Circle(x, y, 48, 106, 5), w, erase: true);
                    c.Draw((x, y) => SdfCanvas.Circle(x, y, 80, 106, 5), w, erase: true);
                    break;
                case "calendar":
                    c.Draw((x, y) => SdfCanvas.RoundedBox(x, y, 64, 56, 46, 42, 10), w);
                    c.Draw((x, y) => SdfCanvas.RoundedBox(x, y, 64, 48, 36, 26, 4), w, erase: true);
                    c.Draw((x, y) => SdfCanvas.Segment(x, y, 40, 96, 40, 114, 10), w);
                    c.Draw((x, y) => SdfCanvas.Segment(x, y, 88, 96, 88, 114, 10), w);
                    c.Draw((x, y) => SdfCanvas.Polygon(x, y, SdfCanvas.StarPoints(64, 46, 20, 9)), w);
                    break;
                case "close":
                    c.Draw((x, y) => SdfCanvas.Segment(x, y, 30, 30, 98, 98, 18), w);
                    c.Draw((x, y) => SdfCanvas.Segment(x, y, 30, 98, 98, 30, 18), w);
                    break;
                case "check":
                    c.Draw((x, y) => SdfCanvas.Segment(x, y, 22, 64, 52, 34, 18), w);
                    c.Draw((x, y) => SdfCanvas.Segment(x, y, 52, 34, 108, 96, 18), w);
                    break;
                case "video":
                    c.Draw((x, y) => SdfCanvas.RoundedBox(x, y, 52, 64, 40, 30, 10), w);
                    c.Draw((x, y) => SdfCanvas.Polygon(x, y, new[] { new Vector2(94, 64), new Vector2(122, 90), new Vector2(122, 38) }), w);
                    c.Draw((x, y) => SdfCanvas.Polygon(x, y, new[] { new Vector2(42, 48), new Vector2(68, 64), new Vector2(42, 80) }), w, erase: true);
                    break;
                case "globe":
                    c.Draw((x, y) => SdfCanvas.Ring(x, y, 64, 64, 44, 9), w);
                    c.Draw((x, y) => SdfCanvas.Segment(x, y, 20, 64, 108, 64, 8), w);
                    c.Draw((x, y) => SdfCanvas.Segment(x, y, 64, 20, 64, 108, 8), w);
                    c.Draw((x, y) => Mathf.Abs(SdfCanvas.Circle(x * 1.8f - 51f, y, 64, 64, 44)) / 1.8f - 4f, w);
                    break;
                case "doc":
                    c.Draw((x, y) => SdfCanvas.RoundedBox(x, y, 64, 64, 36, 48, 8), w);
                    for (int i = 0; i < 4; i++)
                    {
                        float ly = 88 - i * 16;
                        c.Draw((x, y) => SdfCanvas.Segment(x, y, 44, ly, 84, ly, 6), w, erase: true);
                    }
                    break;
                case "back":
                    c.Draw((x, y) => SdfCanvas.Segment(x, y, 30, 64, 100, 64, 16), w);
                    c.Draw((x, y) => SdfCanvas.Segment(x, y, 30, 64, 62, 96, 16), w);
                    c.Draw((x, y) => SdfCanvas.Segment(x, y, 30, 64, 62, 32, 16), w);
                    break;
                case "left":
                    c.Draw((x, y) => SdfCanvas.Segment(x, y, 44, 64, 80, 100, 18), w);
                    c.Draw((x, y) => SdfCanvas.Segment(x, y, 44, 64, 80, 28, 18), w);
                    break;
                case "right":
                    c.Draw((x, y) => SdfCanvas.Segment(x, y, 84, 64, 48, 100, 18), w);
                    c.Draw((x, y) => SdfCanvas.Segment(x, y, 84, 64, 48, 28, 18), w);
                    break;
                case "pointer":
                    // Downward pointing arrow used by the tutorial.
                    c.Draw((x, y) => SdfCanvas.Polygon(x, y, new[] { new Vector2(64, 8), new Vector2(116, 62), new Vector2(84, 62), new Vector2(84, 120), new Vector2(44, 120), new Vector2(44, 62), new Vector2(12, 62) }) - 3f, w);
                    break;
                case "levels":
                    for (int r = 0; r < 2; r++)
                        for (int col = 0; col < 2; col++)
                        {
                            float cx = 40 + col * 48, cy = 40 + r * 48;
                            c.Draw((x, y) => SdfCanvas.RoundedBox(x, y, cx, cy, 19, 19, 6), w);
                        }
                    break;
                case "pause":
                    c.Draw((x, y) => SdfCanvas.RoundedBox(x, y, 44, 64, 13, 42, 6), w);
                    c.Draw((x, y) => SdfCanvas.RoundedBox(x, y, 84, 64, 13, 42, 6), w);
                    break;
                case "trophy":
                    c.Draw((x, y) => SdfCanvas.Polygon(x, y, new[] { new Vector2(30, 112), new Vector2(98, 112), new Vector2(88, 66), new Vector2(64, 52), new Vector2(40, 66) }), w);
                    c.Draw((x, y) => SdfCanvas.Ring(x, y, 30, 92, 16, 8), w);
                    c.Draw((x, y) => SdfCanvas.Ring(x, y, 98, 92, 16, 8), w);
                    c.Draw((x, y) => SdfCanvas.RoundedBox(x, y, 64, 40, 8, 14, 3), w);
                    c.Draw((x, y) => SdfCanvas.RoundedBox(x, y, 64, 20, 30, 9, 4), w);
                    break;
                case "map":
                    c.Draw((x, y) => SdfCanvas.Polygon(x, y, new[] { new Vector2(14, 100), new Vector2(46, 112), new Vector2(82, 100), new Vector2(114, 112), new Vector2(114, 28), new Vector2(82, 16), new Vector2(46, 28), new Vector2(14, 16) }), w);
                    c.Draw((x, y) => SdfCanvas.Segment(x, y, 46, 30, 46, 108, 5), w, erase: true);
                    c.Draw((x, y) => SdfCanvas.Segment(x, y, 82, 20, 82, 98, 5), w, erase: true);
                    break;
                case "heart":
                    c.Draw((x, y) => SdfCanvas.Circle(x, y, 44, 80, 28), w);
                    c.Draw((x, y) => SdfCanvas.Circle(x, y, 84, 80, 28), w);
                    c.Draw((x, y) => SdfCanvas.Polygon(x, y, new[] { new Vector2(18, 72), new Vector2(64, 14), new Vector2(110, 72), new Vector2(64, 90) }), w);
                    break;
                case "gem":
                    c.Draw((x, y) => SdfCanvas.Polygon(x, y, new[] { new Vector2(14, 82), new Vector2(38, 108), new Vector2(90, 108), new Vector2(114, 82), new Vector2(64, 16) }), w);
                    c.Draw((x, y) => SdfCanvas.Segment(x, y, 22, 82, 106, 82, 3), w, erase: true);
                    break;
                case "bolt":
                    c.Draw((x, y) => SdfCanvas.Polygon(x, y, new[] { new Vector2(74, 120), new Vector2(30, 60), new Vector2(60, 60), new Vector2(50, 8), new Vector2(98, 72), new Vector2(68, 72) }), w);
                    break;
                case "eraser":
                    c.Draw((x, y) => SdfCanvas.Polygon(x, y, new[] { new Vector2(14, 56), new Vector2(66, 108), new Vector2(114, 60), new Vector2(62, 8) }), w);
                    c.Draw((x, y) => SdfCanvas.Segment(x, y, 38, 80, 86, 32, 4), w, erase: true);
                    break;
                case "shop":
                    c.Draw((x, y) => SdfCanvas.RoundedBox(x, y, 64, 50, 44, 36, 10), w);
                    c.Draw((x, y) => SdfCanvas.Arc(x, y, 64, 86, 22, 9, 0f, 180f), w);
                    break;
                case "star":
                    c.Draw((x, y) => SdfCanvas.Polygon(x, y, SdfCanvas.StarPoints(64, 60, 56, 24)), w);
                    break;
                case "hand":
                    // Tutorial pointing hand (finger up), drawn with rounded strokes.
                    c.Draw((x, y) => SdfCanvas.Segment(x, y, 56, 60, 56, 116, 22), w);
                    c.Draw((x, y) => SdfCanvas.RoundedBox(x, y, 70, 40, 34, 32, 16), w);
                    c.Draw((x, y) => SdfCanvas.Segment(x, y, 78, 62, 78, 78, 18), w);
                    c.Draw((x, y) => SdfCanvas.Segment(x, y, 96, 58, 96, 72, 16), w);
                    c.Draw((x, y) => SdfCanvas.Segment(x, y, 40, 44, 26, 64, 16), w);
                    break;
                case "snowflake":
                    for (int i = 0; i < 6; i++)
                    {
                        float a = i * 60f * Mathf.Deg2Rad;
                        float ex = 64 + Mathf.Cos(a) * 52, ey = 64 + Mathf.Sin(a) * 52;
                        c.Draw((x, y) => SdfCanvas.Segment(x, y, 64, 64, ex, ey, 10), w);
                        float bx = 64 + Mathf.Cos(a) * 32, by = 64 + Mathf.Sin(a) * 32;
                        float a1 = a + 0.6f, a2 = a - 0.6f;
                        c.Draw((x, y) => SdfCanvas.Segment(x, y, bx, by, bx + Mathf.Cos(a1) * 16, by + Mathf.Sin(a1) * 16, 8), w);
                        c.Draw((x, y) => SdfCanvas.Segment(x, y, bx, by, bx + Mathf.Cos(a2) * 16, by + Mathf.Sin(a2) * 16, 8), w);
                    }
                    break;
                case "chest":
                    c.Draw((x, y) => SdfCanvas.RoundedBox(x, y, 64, 44, 50, 30, 6), w);
                    c.Draw((x, y) => SdfCanvas.RoundedBox(x, y, 64, 86, 50, 18, 14), w);
                    c.Draw((x, y) => SdfCanvas.Segment(x, y, 14, 70, 114, 70, 6), w, erase: true);
                    c.Draw((x, y) => SdfCanvas.RoundedBox(x, y, 64, 66, 10, 14, 3), w);
                    break;
                case "podium":
                    c.Draw((x, y) => SdfCanvas.RoundedBox(x, y, 64, 50, 20, 38, 4), w);
                    c.Draw((x, y) => SdfCanvas.RoundedBox(x, y, 28, 36, 16, 24, 4), w);
                    c.Draw((x, y) => SdfCanvas.RoundedBox(x, y, 100, 30, 16, 18, 4), w);
                    c.Draw((x, y) => SdfCanvas.Polygon(x, y, SdfCanvas.StarPoints(64, 108, 14, 6)), w);
                    break;
                default:
                    c.Draw((x, y) => SdfCanvas.Circle(x, y, 64, 64, 40), w);
                    break;
            }
        }
    }
}
