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
        private float _offset;

        public int Id { get; private set; }
        public float BodyLength => _bodyLen;
        public Vector3 HeadLocal { get; private set; }

        private static Mesh _cone;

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

        public void Build(SnakePiece p, int n, Material mat, Material highlight)
        {
            Id = p.Id;
            _normal = mat;
            _highlight = highlight;
            _path.Clear();
            Vector3 dir = DirVector(p.Dir);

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
                if (_cone == null) _cone = BuildCone();
                var h = new GameObject("Head");
                h.transform.SetParent(transform, false);
                h.AddComponent<MeshFilter>().sharedMesh = _cone;
                _headRenderer = h.AddComponent<MeshRenderer>();
                _headRenderer.shadowCastingMode = ShadowCastingMode.On;
                _head = h.transform;
            }
            SetHighlight(false);
            SetOffset(0f);
        }

        public void SetMaterial(Material m)
        {
            _normal = m;
            SetHighlight(false);
        }

        public void SetHighlight(bool on)
        {
            Material m = on ? _highlight : _normal;
            _renderer.sharedMaterial = m;
            _headRenderer.sharedMaterial = m;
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
            BuildTube(pts);
            _head.localPosition = end;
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

        private void BuildTube(List<Vector3> pts)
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
                    _v.Add(pts[i] + side * (Mathf.Cos(ang) * TubeRadius) + up * (Mathf.Sin(ang) * TubeRadius * 0.85f));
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
            _v.Add(pts[0] + back * TubeRadius * 0.6f); _nrm.Add(back);
            for (int s = 0; s < Sides; s++) { _tri.Add(centre); _tri.Add(s); _tri.Add((s + 1) % Sides); }

            _mesh.Clear();
            _mesh.SetVertices(_v);
            _mesh.SetNormals(_nrm);
            _mesh.SetTriangles(_tri, 0);
            _mesh.RecalculateBounds();
        }

        private static Mesh BuildCone()
        {
            const int sides = 24;
            const float r = 0.19f, back = 0.12f, tip = 0.2f;
            var v = new List<Vector3>(); var t = new List<int>();
            v.Add(new Vector3(0, 0, tip));
            for (int i = 0; i < sides; i++)
            {
                float a = i / (float)sides * Mathf.PI * 2f;
                v.Add(new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r * 0.5f, -back));
            }
            v.Add(new Vector3(0, 0, -back));
            int baseC = v.Count - 1;
            for (int i = 0; i < sides; i++)
            {
                int a = 1 + i, b = 1 + (i + 1) % sides;
                t.Add(0); t.Add(b); t.Add(a);
                t.Add(baseC); t.Add(a); t.Add(b);
            }
            var m = new Mesh { name = "SnakeHead" };
            m.SetVertices(v);
            m.SetTriangles(t, 0);
            m.RecalculateNormals();
            return m;
        }

        private void OnDestroy()
        {
            if (_mesh != null) Destroy(_mesh);
        }
    }
}
