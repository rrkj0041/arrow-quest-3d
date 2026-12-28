using System.Collections.Generic;
using ArrowQuest.Snake;
using UnityEngine;
using UnityEngine.Rendering;

namespace ArrowQuest.Gameplay
{
    /// <summary>
    /// 3D view of one snake arrow: a rounded tube following the arrow's cells with a cone head.
    /// Moving the arrow slides a window along its own path (extended far past the head), so
    /// the body follows the head around every bend, exactly like the puzzle rule says.
    /// Only the moving arrows rebuild their mesh.
    /// </summary>
    public sealed class SnakeArrowView : MonoBehaviour
    {
        public const float TubeRadius = 0.072f;
        public const float Height = 0.12f;
        private const int Sides = 18;
        private const float CornerRadius = 0.38f;

        private readonly List<Vector3> _path = new List<Vector3>();
        private readonly List<float> _cum = new List<float>();
        private float _bodyLen;
        private Mesh _mesh;
        private MeshRenderer _renderer;
        private Transform _head;
        private MeshRenderer _headRenderer;
        private Material _normal, _highlight;
        private Mesh _glowMesh, _shineMesh, _outMesh;
        private MeshRenderer _glowRenderer, _shineRenderer, _headGlowRenderer, _outRenderer;
        private Transform _headGlow;
        private bool _fancy;
        private float _offset;

        public int Id { get; private set; }
        public float BodyLength => _bodyLen;
        public Vector3 HeadLocal { get; private set; }
        public Vector3 FacingDir { get; private set; } = Vector3.forward;


        public static Vector3 CellLocal(int r, int c, int n) => new Vector3(c - (n - 1) * 0.5f, Height, (n - 1) * 0.5f - r);

        public static Vector3 DirVector(SnakeDir d)
        {
            switch (d)
            {
                case SnakeDir.Up: return Vector3.forward;
                case SnakeDir.Right: return Vector3.right;
                case SnakeDir.Down: return Vector3.back;
                default: return Vector3.left;
            }
        }

        /// <summary>Head shape (0 cone, 1 ball, 2 block, 3 diamond, 4 double chevron, 5 blade) and body look.</summary>
        public struct Style
        {
            public int Head;
            public float Thickness, Flat;
            public bool Ribbon;
            /// <summary>Head is bigger and lighter, tail ends in a darker round bulb, so the two ends never look alike.</summary>
            public bool Contrast;
            /// <summary>Sample look: soft glow halo and white shine stripe (null = classic arrow).</summary>
            public Material GlowMat, ShineMat, HeadGlowMat, OutlineMat;
            public static Style Default => new Style { Head = 0, Thickness = 1f };
        }

        private Transform _tail;
        private MeshRenderer _tailRenderer;
        private bool _contrast;
        private static readonly Dictionary<Material, Material> _lightMats = new Dictionary<Material, Material>();
        private static readonly Dictionary<Material, Material> _darkMats = new Dictionary<Material, Material>();

        private static Material Shade(Dictionary<Material, Material> cache, Material m, float toWhite, float toBlack)
        {
            if (m == null) return null;
            if (cache.TryGetValue(m, out Material r) && r != null) return r;
            r = new Material(m);
            Color c = m.color;
            r.color = toWhite > 0f ? Color.Lerp(c, Color.white, toWhite) : Color.Lerp(c, Color.black, toBlack);
            cache[m] = r;
            return r;
        }

        private void ApplyMat(Material m)
        {
            _renderer.sharedMaterial = m;
            bool plain = _contrast && m == _normal;
            _headRenderer.sharedMaterial = plain ? Shade(_lightMats, m, 0.5f, 0f) : m;
            _tailRenderer.sharedMaterial = plain ? Shade(_darkMats, m, 0f, 0.45f) : m;
        }

        private float _radius = TubeRadius;
        private float _flat = 0.85f;
        private Material _tint;

        public void Build(SnakePiece p, int n, Material mat, Material highlight) => Build(p, n, mat, highlight, p.Dir, Style.Default);

        public void Build(SnakePiece p, int n, Material mat, Material highlight, SnakeDir facing, Style style)
        {
            Id = p.Id;
            _normal = mat;
            _highlight = highlight;
            _tint = null;
            _contrast = style.Contrast;
            _radius = TubeRadius * (style.Thickness > 0f ? style.Thickness : 1f) * (style.Ribbon ? 1.45f : 1f);
            _flat = style.Flat > 0f ? style.Flat : (style.Ribbon ? 0.32f : 0.85f);
            _path.Clear();
            Vector3 dir = DirVector(facing);
            FacingDir = dir;

            var pts = new List<Vector3>();
            foreach (var c in p.Cells) pts.Add(CellLocal(c.r, c.c, n));
            if (pts.Count == 1) pts.Insert(0, pts[0] - dir * 0.42f); // one-dot arrows get a short stub

            // Round every bend with a small quadratic curve.
            _path.Add(pts[0]);
            for (int i = 1; i < pts.Count - 1; i++)
            {
                Vector3 a = pts[i - 1], b = pts[i], c = pts[i + 1];
                Vector3 din = (b - a).normalized, dout = (c - b).normalized;
                if (Vector3.Dot(din, dout) > 0.99f) { _path.Add(b); continue; }
                Vector3 p0 = b - din * CornerRadius, p2 = b + dout * CornerRadius;
                for (int s = 0; s <= 6; s++)
                {
                    float t = s / 6f;
                    _path.Add((1 - t) * (1 - t) * p0 + 2 * (1 - t) * t * b + t * t * p2);
                }
            }
            _path.Add(pts[pts.Count - 1]);
            HeadLocal = pts[pts.Count - 1];

            _cum.Clear();
            _cum.Add(0f);
            for (int i = 1; i < _path.Count; i++) _cum.Add(_cum[i - 1] + Vector3.Distance(_path[i - 1], _path[i]));
            _bodyLen = _cum[_cum.Count - 1];
            // Exit run: straight on past the board edge.
            float run = n + _bodyLen + 6f;
            _path.Add(HeadLocal + dir * run);
            _cum.Add(_bodyLen + run);

            if (_mesh == null)
            {
                _mesh = new Mesh { name = "Snake" };
                _mesh.MarkDynamic();
                gameObject.AddComponent<MeshFilter>().sharedMesh = _mesh;
                _renderer = gameObject.AddComponent<MeshRenderer>();
                _renderer.shadowCastingMode = ShadowCastingMode.On;
                var h = new GameObject("Head");
                h.transform.SetParent(transform, false);
                h.AddComponent<MeshFilter>();
                _headRenderer = h.AddComponent<MeshRenderer>();
                _headRenderer.shadowCastingMode = ShadowCastingMode.On;
                _head = h.transform;
                var tl = new GameObject("Tail");
                tl.transform.SetParent(transform, false);
                tl.AddComponent<MeshFilter>().sharedMesh = HeadMesh(1);
                _tailRenderer = tl.AddComponent<MeshRenderer>();
                _tailRenderer.shadowCastingMode = ShadowCastingMode.On;
                _tail = tl.transform;
            }
            _tail.gameObject.SetActive(_contrast);
            _head.localScale = Vector3.one * (_contrast ? 1.4f : 1f);
            _tail.localScale = Vector3.one * (_radius * 1.55f / 0.17f);
            _head.GetComponent<MeshFilter>().sharedMesh = HeadMesh(style.Head);
            SetupFancy(style);
            SetHighlight(false);
            SetOffset(0f);
        }

        /// <summary>Overrides the arrow's look (red flash for blockers, idle glow); null restores it.</summary>
        public void SetTint(Material m)
        {
            _tint = m;
            Material use = m != null ? m : _normal;
            ApplyMat(use);
            if (_fancy) { _glowRenderer.enabled = m == null; _headGlowRenderer.enabled = m == null; }
        }

        public void SetMaterial(Material m)
        {
            _normal = m;
            SetHighlight(false);
        }

        public void SetHighlight(bool on)
        {
            Material m = on ? _highlight : (_tint != null ? _tint : _normal);
            ApplyMat(m);
            if (_fancy) { bool g = !on && _tint == null; _glowRenderer.enabled = g; _headGlowRenderer.enabled = g; if (_outRenderer != null) _outRenderer.enabled = _tint == null; }
        }

        public float Offset => _offset;

        /// <summary>Slides the arrow <paramref name="o"/> units along its own path.</summary>
        public void SetOffset(float o)
        {
            _offset = o;
            float a = o, b = o + _bodyLen;
            var pts = new List<Vector3> { Sample(a, out _) };
            for (int i = 0; i < _path.Count; i++) if (_cum[i] > a + 0.001f && _cum[i] < b - 0.001f) pts.Add(_path[i]);
            Vector3 end = Sample(b, out Vector3 tangent);
            pts.Add(end);
            BuildTube(pts, _mesh, _radius, _flat, 0f);
            if (_fancy)
            {
                BuildRibbon(pts, _glowMesh, _radius * 4.6f, 0.002f);
                if (_outRenderer != null) BuildTube(pts, _outMesh, _radius * 1.75f, _flat, -0.004f);
                BuildTube(pts, _shineMesh, _radius * 0.3f, 1f, _radius * _flat * 0.78f);
                _headGlow.localPosition = end;
            }
            _head.localPosition = end;
            _tail.localPosition = pts[0];
            _head.localRotation = Quaternion.LookRotation(tangent, Vector3.up);
        }

        public Vector3 HeadPosition => _head != null ? _head.localPosition : HeadLocal;

        private Vector3 Sample(float s, out Vector3 tangent)
        {
            s = Mathf.Clamp(s, 0f, _cum[_cum.Count - 1]);
            for (int i = 1; i < _path.Count; i++)
            {
                if (s <= _cum[i] || i == _path.Count - 1)
                {
                    float seg = _cum[i] - _cum[i - 1];
                    float t = seg > 1e-5f ? (s - _cum[i - 1]) / seg : 0f;
                    tangent = (_path[i] - _path[i - 1]).normalized;
                    return Vector3.Lerp(_path[i - 1], _path[i], t);
                }
            }
            tangent = Vector3.forward;
            return _path[0];
        }

        private readonly List<Vector3> _v = new List<Vector3>();
        private readonly List<Vector3> _nrm = new List<Vector3>();
        private readonly List<int> _tri = new List<int>();

        private void BuildTube(List<Vector3> pts, Mesh mesh, float radius, float flat, float lift)
        {
            _v.Clear(); _nrm.Clear(); _tri.Clear();
            int rings = pts.Count;
            for (int i = 0; i < rings; i++)
            {
                Vector3 fwd;
                if (i == 0) fwd = pts[1] - pts[0];
                else if (i == rings - 1) fwd = pts[i] - pts[i - 1];
                else fwd = (pts[i + 1] - pts[i - 1]);
                if (fwd.sqrMagnitude < 1e-8f) fwd = Vector3.forward;
                fwd.Normalize();
                Vector3 side = Vector3.Cross(Vector3.up, fwd).normalized;
                Vector3 up = Vector3.Cross(fwd, side);
                for (int s = 0; s < Sides; s++)
                {
                    float ang = s / (float)Sides * Mathf.PI * 2f;
                    Vector3 n = side * Mathf.Cos(ang) + up * Mathf.Sin(ang);
                    // Slightly flattened tube reads better from the top-down camera.
                    _v.Add(pts[i] + side * (Mathf.Cos(ang) * radius) + up * (Mathf.Sin(ang) * radius * flat + lift));
                    _nrm.Add(n);
                }
            }
            for (int i = 0; i < rings - 1; i++)
                for (int s = 0; s < Sides; s++)
                {
                    int a = i * Sides + s, b = i * Sides + (s + 1) % Sides, c = a + Sides, d = b + Sides;
                    _tri.Add(a); _tri.Add(c); _tri.Add(b);
                    _tri.Add(b); _tri.Add(c); _tri.Add(d);
                }
            // Tail cap.
            int centre = _v.Count;
            Vector3 back = (pts[0] - pts[1]).normalized;
            _v.Add(pts[0] + back * radius * 0.6f + Vector3.up * lift); _nrm.Add(back);
            for (int s = 0; s < Sides; s++) { _tri.Add(centre); _tri.Add(s); _tri.Add((s + 1) % Sides); }

            mesh.Clear();
            mesh.SetVertices(_v);
            mesh.SetNormals(_nrm);
            mesh.SetTriangles(_tri, 0);
            mesh.RecalculateBounds();
        }

        private void SetupFancy(Style style)
        {
            _fancy = style.GlowMat != null && style.ShineMat != null;
            if (_glowRenderer == null && _fancy)
            {
                _glowMesh = new Mesh { name = "SnakeGlow" }; _glowMesh.MarkDynamic();
                _shineMesh = new Mesh { name = "SnakeShine" }; _shineMesh.MarkDynamic();
                _glowRenderer = Child("Glow", _glowMesh);
                if (style.OutlineMat != null) { _outMesh = new Mesh { name = "SnakeOutline" }; _outMesh.MarkDynamic(); _outRenderer = Child("Outline", _outMesh); }
                _shineRenderer = Child("Shine", _shineMesh);
                var hg = new GameObject("HeadGlow");
                hg.transform.SetParent(transform, false);
                hg.AddComponent<MeshFilter>().sharedMesh = GlowQuad();
                _headGlow = hg.transform;
                _headGlowRenderer = hg.AddComponent<MeshRenderer>();
                _headGlowRenderer.shadowCastingMode = ShadowCastingMode.Off;
                _headGlowRenderer.receiveShadows = false;
            }
            if (_glowRenderer == null) return;
            _glowRenderer.enabled = _shineRenderer.enabled = _headGlowRenderer.enabled = _fancy;
            if (!_fancy) return;
            _glowRenderer.sharedMaterial = style.GlowMat;
            if (_outRenderer != null) { _outRenderer.sharedMaterial = style.OutlineMat; _outRenderer.enabled = true; }
            _headGlowRenderer.sharedMaterial = style.HeadGlowMat != null ? style.HeadGlowMat : style.GlowMat;
            _shineRenderer.sharedMaterial = style.ShineMat;
            _headGlow.localScale = Vector3.one * 0.95f;
        }

        private static Mesh _quad;

        private static Mesh GlowQuad()
        {
            if (_quad != null) return _quad;
            _quad = new Mesh { name = "GlowQuad" };
            _quad.vertices = new[] { new Vector3(-.5f, 0, -.5f), new Vector3(-.5f, 0, .5f), new Vector3(.5f, 0, .5f), new Vector3(.5f, 0, -.5f) };
            _quad.uv = new[] { new Vector2(0, 0), new Vector2(0, 1), new Vector2(1, 1), new Vector2(1, 0) };
            _quad.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            return _quad;
        }

        private readonly List<Color32> _col = new List<Color32>();

        /// <summary>Flat ribbon along the path whose alpha fades smoothly from the centre line to both edges (soft glow).</summary>
        private void BuildRibbon(List<Vector3> pts, Mesh mesh, float halfWidth, float lift)
        {
            _v.Clear(); _tri.Clear(); _col.Clear();
            float[] off = { -1f, -0.55f, 0f, 0.55f, 1f };
            byte[] al = { 0, 70, 150, 70, 0 };
            int rings = pts.Count;
            for (int i = 0; i < rings; i++)
            {
                Vector3 fwd = i == 0 ? pts[1] - pts[0] : (i == rings - 1 ? pts[i] - pts[i - 1] : pts[i + 1] - pts[i - 1]);
                if (fwd.sqrMagnitude < 1e-8f) fwd = Vector3.forward;
                Vector3 side = Vector3.Cross(Vector3.up, fwd.normalized);
                for (int k = 0; k < 5; k++)
                {
                    _v.Add(pts[i] + side * (off[k] * halfWidth) + Vector3.up * lift);
                    _col.Add(new Color32(255, 255, 255, al[k]));
                }
            }
            for (int i = 0; i < rings - 1; i++)
                for (int k = 0; k < 4; k++)
                {
                    int a = i * 5 + k, b = a + 1, c = a + 5, d = b + 5;
                    _tri.Add(a); _tri.Add(b); _tri.Add(c);
                    _tri.Add(b); _tri.Add(d); _tri.Add(c);
                }
            mesh.Clear();
            mesh.SetVertices(_v);
            mesh.SetColors(_col);
            mesh.SetTriangles(_tri, 0);
            mesh.RecalculateBounds();
        }

        private MeshRenderer Child(string name, Mesh m)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = m;
            var r = go.AddComponent<MeshRenderer>();
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            return r;
        }

        private static readonly Mesh[] _heads = new Mesh[7];

        /// <summary>Head meshes, one per shape. Shapes read differently from above, so colourblind
        /// players can tell arrows apart without relying on colour.</summary>
        public static Mesh HeadMesh(int shape)
        {
            shape = Mathf.Clamp(shape, 0, _heads.Length - 1);
            if (_heads[shape] != null) return _heads[shape];
            var v = new List<Vector3>(); var t = new List<int>();
            switch (shape)
            {
                case 1: AddSphere(v, t, new Vector3(0f, 0f, 0.02f), 0.17f); break;
                case 2: AddBox(v, t, new Vector3(0f, 0f, 0.03f), new Vector3(0.32f, 0.16f, 0.26f)); break;
                case 3: AddCone(v, t, 4, 0.2f, 0.16f, 0.26f, 0.6f, 0f, true); break;
                case 4:
                    AddCone(v, t, 24, 0.17f, 0.08f, 0.16f, 0.5f, 0.08f, false);
                    AddCone(v, t, 24, 0.17f, 0.08f, 0.16f, 0.5f, -0.12f, false);
                    break;
                case 5: AddCone(v, t, 3, 0.24f, 0.1f, 0.24f, 0.28f, 0f, false); break;
                case 6: AddCone(v, t, 3, 0.30f, 0.14f, 0.34f, 0.30f, 0.02f, false); break; // flat solid triangle head (reference look)
                default: AddCone(v, t, 24, 0.19f, 0.12f, 0.2f, 0.5f, 0f, false); break;
            }
            var m = new Mesh { name = "SnakeHead" + shape };
            m.SetVertices(v);
            m.SetTriangles(t, 0);
            m.RecalculateNormals();
            m.RecalculateBounds();
            _heads[shape] = m;
            return m;
        }

        /// <summary>Cone pointing +z. <paramref name="doubled"/> adds a rear point (diamond).</summary>
        private static void AddCone(List<Vector3> v, List<int> t, int sides, float r, float back, float tip, float squash, float z, bool doubled)
        {
            int o = v.Count;
            v.Add(new Vector3(0, 0, z + tip));
            float rot = sides == 4 ? Mathf.PI * 0.25f : (sides == 3 ? Mathf.PI * 0.5f : 0f);
            for (int i = 0; i < sides; i++)
            {
                float a = i / (float)sides * Mathf.PI * 2f + rot;
                v.Add(new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r * squash, z - back * (doubled ? 0f : 1f)));
            }
            v.Add(new Vector3(0, 0, z - back - (doubled ? back : 0f)));
            int baseC = v.Count - 1;
            for (int i = 0; i < sides; i++)
            {
                int a = o + 1 + i, b = o + 1 + (i + 1) % sides;
                t.Add(o); t.Add(b); t.Add(a);
                t.Add(baseC); t.Add(a); t.Add(b);
            }
        }

        private static void AddSphere(List<Vector3> v, List<int> t, Vector3 c, float r)
        {
            const int lat = 8, lon = 14;
            int o = v.Count;
            for (int i = 0; i <= lat; i++)
            {
                float th = i / (float)lat * Mathf.PI;
                for (int j = 0; j < lon; j++)
                {
                    float ph = j / (float)lon * Mathf.PI * 2f;
                    v.Add(c + new Vector3(Mathf.Sin(th) * Mathf.Cos(ph), Mathf.Cos(th) * 0.8f, Mathf.Sin(th) * Mathf.Sin(ph)) * r);
                }
            }
            for (int i = 0; i < lat; i++)
                for (int j = 0; j < lon; j++)
                {
                    int a = o + i * lon + j, b = o + i * lon + (j + 1) % lon, d = a + lon, e = b + lon;
                    t.Add(a); t.Add(d); t.Add(b); // same winding as the cone (Unity: clockwise = front)
                    t.Add(b); t.Add(d); t.Add(e);
                }
        }

        private static void AddBox(List<Vector3> v, List<int> t, Vector3 c, Vector3 size)
        {
            Vector3 h = size * 0.5f;
            Vector3[] n = { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };
            foreach (Vector3 f in n)
            {
                Vector3 u = Mathf.Abs(f.y) > 0.5f ? Vector3.right : Vector3.up;
                Vector3 w = Vector3.Cross(f, u);
                int o = v.Count;
                Vector3 centre = c + Vector3.Scale(f, h);
                Vector3 du = Vector3.Scale(u, h), dw = Vector3.Scale(w, h);
                v.Add(centre - du - dw); v.Add(centre - du + dw); v.Add(centre + du + dw); v.Add(centre + du - dw);
                t.Add(o); t.Add(o + 1); t.Add(o + 2);
                t.Add(o); t.Add(o + 2); t.Add(o + 3);
            }
        }

        private void OnDestroy()
        {
            if (_mesh != null) Destroy(_mesh);
            if (_glowMesh != null) Destroy(_glowMesh);
            if (_shineMesh != null) Destroy(_shineMesh);
        }
    }
}
