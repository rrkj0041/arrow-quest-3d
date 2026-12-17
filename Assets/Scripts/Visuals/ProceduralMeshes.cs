using System;
using System.Collections.Generic;
using UnityEngine;

namespace ArrowQuest.Visuals
{
    /// <summary>
    /// Small helper to assemble meshes with explicit normals and optional sub-meshes
    /// (one material per sub-mesh). Triangle winding is fixed automatically from a "facing"
    /// hint, so faces are never accidentally inside-out.
    /// </summary>
    public sealed class MeshBuilder
    {
        public readonly List<Vector3> Vertices = new List<Vector3>(1024);
        public readonly List<Vector3> Normals = new List<Vector3>(1024);
        public readonly List<Vector2> Uvs = new List<Vector2>(1024);
        public readonly List<Color32> Colors = new List<Color32>(1024);
        private readonly List<List<int>> _subMeshes = new List<List<int>> { new List<int>(4096) };
        public int SubMesh { get; set; }
        public Color32 VertexColor = new Color32(255, 255, 255, 255);

        private List<int> Current
        {
            get
            {
                while (_subMeshes.Count <= SubMesh) _subMeshes.Add(new List<int>(1024));
                return _subMeshes[SubMesh];
            }
        }

        public int Add(Vector3 p, Vector3 n, Vector2 uv)
        {
            Vertices.Add(p);
            Normals.Add(n.sqrMagnitude > 0f ? n.normalized : Vector3.up);
            Uvs.Add(uv);
            Colors.Add(VertexColor);
            return Vertices.Count - 1;
        }

        public int Add(Vector3 p, Vector3 n) => Add(p, n, new Vector2(p.x, p.z));

        /// <summary>Adds a triangle whose front face points along <paramref name="facing"/>.</summary>
        public void Tri(int a, int b, int c, Vector3 facing)
        {
            Vector3 pa = Vertices[a];
            Vector3 cross = Vector3.Cross(Vertices[b] - pa, Vertices[c] - pa);
            if (Vector3.Dot(cross, facing) < 0f)
            {
                int t = b;
                b = c;
                c = t;
            }
            List<int> list = Current;
            list.Add(a);
            list.Add(b);
            list.Add(c);
        }

        public void Quad(int a, int b, int c, int d, Vector3 facing)
        {
            Tri(a, b, c, facing);
            Tri(a, c, d, facing);
        }

        /// <summary>Flat-shaded triangle with its own vertices (faceted low-poly look).</summary>
        public void FlatTri(Vector3 a, Vector3 b, Vector3 c, Vector3 outwardHint)
        {
            Vector3 n = Vector3.Cross(b - a, c - a).normalized;
            if (Vector3.Dot(n, outwardHint) < 0f) n = -n;
            int ia = Add(a, n);
            int ib = Add(b, n);
            int ic = Add(c, n);
            Tri(ia, ib, ic, n);
        }

        public Mesh Build(string name)
        {
            var mesh = new Mesh { name = name };
            if (Vertices.Count > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(Vertices);
            mesh.SetNormals(Normals);
            mesh.SetUVs(0, Uvs);
            mesh.SetColors(Colors);
            while (_subMeshes.Count <= SubMesh) _subMeshes.Add(new List<int>());
            mesh.subMeshCount = _subMeshes.Count;
            for (int i = 0; i < _subMeshes.Count; i++) mesh.SetTriangles(_subMeshes[i], i);
            mesh.RecalculateBounds();
            mesh.UploadMeshData(false);
            return mesh;
        }
    }

    /// <summary>
    /// Procedurally generated, original low-poly models: rounded arrow tiles, arrow symbols,
    /// boards, faceted snowy mountains, pine trees, ice crystals, huts, stars and more.
    /// Each mesh is generated once and shared, keeping memory and draw setup cheap.
    /// </summary>
    public static class ProceduralMeshes
    {
        private static readonly Dictionary<string, Mesh> Cache = new Dictionary<string, Mesh>();

        public static Mesh Cached(string key, Func<Mesh> create)
        {
            if (Cache.TryGetValue(key, out Mesh m) && m != null) return m;
            m = create();
            Cache[key] = m;
            return m;
        }

        // ------------------------------------------------------------------ Rounded box
        /// <summary>Box centred at origin with smoothly rounded edges and corners.</summary>
        public static Mesh RoundedBox(Vector3 size, float radius, int segments = 5)
        {
            string key = $"rbox{size.x:F2}_{size.y:F2}_{size.z:F2}_{radius:F2}_{segments}";
            return Cached(key, () => BuildRoundedBox(size, radius, segments));
        }

        private static Mesh BuildRoundedBox(Vector3 size, float radius, int seg)
        {
            var mb = new MeshBuilder();
            Vector3 half = size * 0.5f;
            radius = Mathf.Min(radius, Mathf.Min(half.x, Mathf.Min(half.y, half.z)) * 0.99f);
            Vector3 inner = half - Vector3.one * radius;
            Vector3[] normals = { Vector3.up, Vector3.down, Vector3.right, Vector3.left, Vector3.forward, Vector3.back };
            int n = seg * 2; // subdivisions per face
            foreach (Vector3 face in normals)
            {
                Vector3 u = Mathf.Abs(face.y) > 0.5f ? Vector3.right : Vector3.up;
                Vector3 v = Vector3.Cross(face, u);
                var idx = new int[n + 1, n + 1];
                for (int i = 0; i <= n; i++)
                {
                    for (int j = 0; j <= n; j++)
                    {
                        float a = i / (float)n * 2f - 1f;
                        float b = j / (float)n * 2f - 1f;
                        Vector3 onCube = Vector3.Scale(face + u * a + v * b, half);
                        var c = new Vector3(Mathf.Clamp(onCube.x, -inner.x, inner.x), Mathf.Clamp(onCube.y, -inner.y, inner.y), Mathf.Clamp(onCube.z, -inner.z, inner.z));
                        Vector3 dir = onCube - c;
                        Vector3 nrm = dir.sqrMagnitude > 1e-8f ? dir.normalized : face;
                        Vector3 p = c + nrm * radius;
                        idx[i, j] = mb.Add(p, nrm, new Vector2(i / (float)n, j / (float)n));
                    }
                }
                for (int i = 0; i < n; i++)
                    for (int j = 0; j < n; j++)
                        mb.Quad(idx[i, j], idx[i + 1, j], idx[i + 1, j + 1], idx[i, j + 1], face);
            }
            return mb.Build("RoundedBox");
        }

        // ------------------------------------------------------------------ Arrow symbol
        /// <summary>Flat extruded arrow pointing +Z, lying in XZ, base at y = 0.</summary>
        public static Mesh ArrowSymbol(float length = 0.62f, float width = 0.5f, float height = 0.05f) =>
            Cached($"arrowSym{length:F2}_{width:F2}_{height:F2}", () =>
            {
                var mb = new MeshBuilder();
                float headLen = length * 0.48f;
                float shaftW = width * 0.38f;
                float z0 = -length * 0.5f, zHead = length * 0.5f - headLen, z1 = length * 0.5f;
                // Shaft (rounded tail) and head as two convex prisms.
                var shaft = new List<Vector2>();
                const int tailSteps = 6;
                for (int s = 0; s <= tailSteps; s++)
                {
                    float ang = Mathf.PI + s / (float)tailSteps * Mathf.PI;
                    shaft.Add(new Vector2(Mathf.Cos(ang) * shaftW * 0.5f, z0 + shaftW * 0.5f + Mathf.Sin(ang) * shaftW * 0.5f));
                }
                shaft.Add(new Vector2(shaftW * 0.5f, zHead + 0.01f));
                shaft.Add(new Vector2(-shaftW * 0.5f, zHead + 0.01f));
                ExtrudeConvex(mb, shaft, height);
                var head = new List<Vector2>
                {
                    new Vector2(-width * 0.5f, zHead),
                    new Vector2(width * 0.5f, zHead),
                    new Vector2(0f, z1)
                };
                ExtrudeConvex(mb, head, height);
                return mb.Build("ArrowSymbol");
            });

        /// <summary>Extrudes a convex polygon (XZ outline, any winding) from y = 0 to y = h.</summary>
        public static void ExtrudeConvex(MeshBuilder mb, List<Vector2> outline, float h)
        {
            Vector2 centre = Vector2.zero;
            foreach (Vector2 p in outline) centre += p;
            centre /= outline.Count;
            int top = mb.Add(new Vector3(centre.x, h, centre.y), Vector3.up);
            var topIdx = new int[outline.Count];
            for (int i = 0; i < outline.Count; i++) topIdx[i] = mb.Add(new Vector3(outline[i].x, h, outline[i].y), Vector3.up);
            for (int i = 0; i < outline.Count; i++) mb.Tri(top, topIdx[i], topIdx[(i + 1) % outline.Count], Vector3.up);
            for (int i = 0; i < outline.Count; i++)
            {
                Vector2 a = outline[i], b = outline[(i + 1) % outline.Count];
                Vector2 edge = b - a;
                var side = new Vector3(edge.y, 0f, -edge.x);
                Vector2 mid = (a + b) * 0.5f - centre;
                if (Vector3.Dot(side, new Vector3(mid.x, 0f, mid.y)) < 0f) side = -side;
                int i0 = mb.Add(new Vector3(a.x, 0f, a.y), side);
                int i1 = mb.Add(new Vector3(b.x, 0f, b.y), side);
                int i2 = mb.Add(new Vector3(b.x, h, b.y), side);
                int i3 = mb.Add(new Vector3(a.x, h, a.y), side);
                mb.Quad(i0, i1, i2, i3, side);
            }
        }

        // ------------------------------------------------------------------ Board
        /// <summary>Rounded rectangular slab centred at origin, top face at y = 0.</summary>
        public static Mesh RoundedBoard(float width, float depth, float cornerRadius, float thickness) =>
            Cached($"board{width:F2}x{depth:F2}_{cornerRadius:F2}_{thickness:F2}", () => BuildRoundedBoard(width, depth, cornerRadius, thickness));

        private static Mesh BuildRoundedBoard(float width, float depth, float cornerRadius, float thickness)
        {
            var mb = new MeshBuilder();
            const int cornerSteps = 8;
            float bevel = Mathf.Min(0.12f, cornerRadius * 0.4f);
            float hw = width * 0.5f - cornerRadius;
            float hd = depth * 0.5f - cornerRadius;
            var centers = new[] { new Vector2(hw, hd), new Vector2(-hw, hd), new Vector2(-hw, -hd), new Vector2(hw, -hd) };
            var outline = new List<Vector2>();
            var normals = new List<Vector2>();
            for (int c = 0; c < 4; c++)
            {
                for (int s = 0; s <= cornerSteps; s++)
                {
                    float a = (c * 90f + s * 90f / cornerSteps) * Mathf.Deg2Rad;
                    var n = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                    outline.Add(centers[c] + n * cornerRadius);
                    normals.Add(n);
                }
            }
            int count = outline.Count;
            int centre = mb.Add(Vector3.zero, Vector3.up);
            var topIdx = new int[count];
            for (int i = 0; i < count; i++)
            {
                Vector2 p = outline[i] - normals[i] * bevel;
                topIdx[i] = mb.Add(new Vector3(p.x, 0f, p.y), Vector3.up);
            }
            for (int i = 0; i < count; i++) mb.Tri(centre, topIdx[i], topIdx[(i + 1) % count], Vector3.up);

            const int bevelSteps = 3;
            int[] prev = null;
            for (int s = 0; s <= bevelSteps + 1; s++)
            {
                var ring = new int[count];
                for (int i = 0; i < count; i++)
                {
                    Vector3 n3, p3;
                    Vector2 nn = normals[i];
                    if (s <= bevelSteps)
                    {
                        float a = s / (float)bevelSteps * Mathf.PI * 0.5f;
                        Vector2 p = outline[i] - nn * bevel + nn * (Mathf.Sin(a) * bevel);
                        float y = -bevel + Mathf.Cos(a) * bevel;
                        p3 = new Vector3(p.x, y, p.y);
                        n3 = new Vector3(nn.x * Mathf.Sin(a), Mathf.Cos(a), nn.y * Mathf.Sin(a));
                    }
                    else
                    {
                        p3 = new Vector3(outline[i].x, -thickness, outline[i].y);
                        n3 = new Vector3(nn.x, 0f, nn.y);
                    }
                    ring[i] = mb.Add(p3, n3);
                }
                if (prev != null)
                {
                    for (int i = 0; i < count; i++)
                    {
                        Vector2 nn = (normals[i] + normals[(i + 1) % count]) * 0.5f;
                        mb.Quad(prev[i], prev[(i + 1) % count], ring[(i + 1) % count], ring[i], new Vector3(nn.x, 0.2f, nn.y));
                    }
                }
                prev = ring;
            }
            return mb.Build("RoundedBoard");
        }

        /// <summary>Rectangular outline strip (frame) in XZ at y = 0, used for the glowing exit border.</summary>
        public static Mesh FrameStrip(float width, float depth, float thickness) =>
            Cached($"frame{width:F2}x{depth:F2}_{thickness:F2}", () =>
            {
                var mb = new MeshBuilder();
                float hw = width * 0.5f, hd = depth * 0.5f, t = thickness;
                void Rect(float x0, float z0, float x1, float z1)
                {
                    int a = mb.Add(new Vector3(x0, 0, z0), Vector3.up, new Vector2(0, 0));
                    int b = mb.Add(new Vector3(x1, 0, z0), Vector3.up, new Vector2(1, 0));
                    int c = mb.Add(new Vector3(x1, 0, z1), Vector3.up, new Vector2(1, 1));
                    int d = mb.Add(new Vector3(x0, 0, z1), Vector3.up, new Vector2(0, 1));
                    mb.Quad(a, b, c, d, Vector3.up);
                }
                Rect(-hw - t, hd, hw + t, hd + t);
                Rect(-hw - t, -hd - t, hw + t, -hd);
                Rect(-hw - t, -hd, -hw, hd);
                Rect(hw, -hd, hw + t, hd);
                return mb.Build("Frame");
            });

        // ------------------------------------------------------------------ Discs / cylinders
        public static Mesh Cylinder(float radius, float height, int sides, bool smooth = true) =>
            Cached($"cyl{radius:F2}_{height:F2}_{sides}_{smooth}", () =>
            {
                var mb = new MeshBuilder();
                int top = mb.Add(new Vector3(0, height, 0), Vector3.up);
                int bot = mb.Add(Vector3.zero, Vector3.down);
                var ringTop = new int[sides];
                var ringBot = new int[sides];
                for (int i = 0; i < sides; i++)
                {
                    float a = i / (float)sides * Mathf.PI * 2f;
                    var d = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                    ringTop[i] = mb.Add(d * radius + Vector3.up * height, Vector3.up);
                    ringBot[i] = mb.Add(d * radius, Vector3.down);
                }
                for (int i = 0; i < sides; i++)
                {
                    int j = (i + 1) % sides;
                    mb.Tri(top, ringTop[i], ringTop[j], Vector3.up);
                    mb.Tri(bot, ringBot[i], ringBot[j], Vector3.down);
                    float a0 = i / (float)sides * Mathf.PI * 2f, a1 = (i + 1) / (float)sides * Mathf.PI * 2f;
                    var d0 = new Vector3(Mathf.Cos(a0), 0, Mathf.Sin(a0));
                    var d1 = new Vector3(Mathf.Cos(a1), 0, Mathf.Sin(a1));
                    Vector3 n0 = smooth ? d0 : (d0 + d1).normalized;
                    Vector3 n1 = smooth ? d1 : (d0 + d1).normalized;
                    int s0 = mb.Add(d0 * radius, n0), s1 = mb.Add(d1 * radius, n1);
                    int s2 = mb.Add(d1 * radius + Vector3.up * height, n1), s3 = mb.Add(d0 * radius + Vector3.up * height, n0);
                    mb.Quad(s0, s1, s2, s3, (d0 + d1).normalized);
                }
                return mb.Build("Cylinder");
            });

        // ------------------------------------------------------------------ Low-poly nature
        private static float Hash(int a, int b)
        {
            unchecked
            {
                uint h = (uint)(a * 374761393 + b * 668265263);
                h = (h ^ (h >> 13)) * 1274126177u;
                return ((h ^ (h >> 16)) & 0xFFFFFF) / (float)0xFFFFFF;
            }
        }

        /// <summary>
        /// Faceted mountain, base radius 1 and height 1 (scale per instance). Sub-mesh 0 is rock,
        /// sub-mesh 1 is the snow cap (faces above <paramref name="snowLine"/>).
        /// </summary>
        public static Mesh Mountain(int variant, float snowLine = 0.58f) => Cached($"mount{variant}_{snowLine:F2}", () =>
        {
            var mb = new MeshBuilder();
            int sides = 7 + variant % 3;
            float[] ringH = { 0f, 0.32f, 0.6f, 0.84f };
            float[] ringR = { 1f, 0.72f, 0.42f, 0.17f };
            var rings = new Vector3[ringH.Length, sides];
            for (int r = 0; r < ringH.Length; r++)
            {
                for (int i = 0; i < sides; i++)
                {
                    float a = (i + Hash(variant, r * 31 + i) * 0.5f) / sides * Mathf.PI * 2f;
                    float rad = ringR[r] * (0.82f + Hash(variant * 7 + r, i) * 0.36f);
                    float h = ringH[r] + (r == 0 ? 0f : (Hash(i, variant + r * 13) - 0.5f) * 0.08f);
                    rings[r, i] = new Vector3(Mathf.Cos(a) * rad, h, Mathf.Sin(a) * rad);
                }
            }
            var apex = new Vector3((Hash(variant, 99) - 0.5f) * 0.12f, 1f, (Hash(variant, 98) - 0.5f) * 0.12f);
            void Face(Vector3 a, Vector3 b, Vector3 c)
            {
                float cy = (a.y + b.y + c.y) / 3f;
                mb.SubMesh = cy > snowLine ? 1 : 0;
                Vector3 centre = (a + b + c) / 3f;
                mb.FlatTri(a, b, c, new Vector3(centre.x, 0.25f, centre.z));
            }
            for (int r = 0; r < ringH.Length - 1; r++)
            {
                for (int i = 0; i < sides; i++)
                {
                    int j = (i + 1) % sides;
                    Face(rings[r, i], rings[r, j], rings[r + 1, j]);
                    Face(rings[r, i], rings[r + 1, j], rings[r + 1, i]);
                }
            }
            for (int i = 0; i < sides; i++) Face(rings[ringH.Length - 1, i], rings[ringH.Length - 1, (i + 1) % sides], apex);
            mb.SubMesh = 1; // ensure two sub-meshes exist even if the cap is tiny
            return mb.Build("Mountain");
        });

        /// <summary>
        /// Pine tree about 1 unit tall. Sub-meshes: 0 trunk, 1 foliage, 2 snow caps (empty when snowy = false).
        /// </summary>
        public static Mesh PineTree(int variant, bool snowy) => Cached($"pine{variant}_{snowy}", () =>
        {
            var mb = new MeshBuilder();
            int sides = 7;
            mb.SubMesh = 0;
            AddCone(mb, 0.07f, 0.06f, 0f, 0.25f, 5, false);
            float y = 0.18f;
            float rad = 0.42f + Hash(variant, 1) * 0.06f;
            for (int tier = 0; tier < 3; tier++)
            {
                float h = 0.42f - tier * 0.06f;
                mb.SubMesh = 1;
                AddCone(mb, rad, 0f, y, y + h, sides, true);
                if (snowy)
                {
                    mb.SubMesh = 2;
                    float capY = y + h * 0.55f;
                    AddCone(mb, rad * 0.5f, 0f, capY, y + h + 0.012f, sides, true, Hash(variant, tier) * 3f);
                }
                y += h * 0.55f;
                rad *= 0.74f;
            }
            mb.SubMesh = 2;
            return mb.Build("Pine");
        });

        /// <summary>Round broadleaf tree (forest world). Sub-meshes: 0 trunk, 1 foliage.</summary>
        public static Mesh RoundTree(int variant) => Cached($"roundtree{variant}", () =>
        {
            var mb = new MeshBuilder();
            mb.SubMesh = 0;
            AddCone(mb, 0.08f, 0.06f, 0f, 0.4f, 6, false);
            mb.SubMesh = 1;
            AddIcosphere(mb, new Vector3(0, 0.62f, 0), 0.34f + Hash(variant, 2) * 0.06f, variant);
            AddIcosphere(mb, new Vector3(0.16f, 0.5f, 0.05f), 0.2f, variant + 1);
            return mb.Build("RoundTree");
        });

        /// <summary>Giant mushroom (marsh world). Sub-meshes: 0 stem, 1 cap.</summary>
        public static Mesh Mushroom(int variant) => Cached($"mushroom{variant}", () =>
        {
            var mb = new MeshBuilder();
            float h = 0.32f + Hash(variant, 7) * 0.2f;
            mb.SubMesh = 0;
            AddCone(mb, 0.07f, 0.05f, 0f, h, 8, false);
            mb.SubMesh = 1;
            float r = 0.26f + Hash(variant, 9) * 0.12f;
            AddCone(mb, r, r * 0.92f, h - 0.02f, h + 0.04f, 12, false);
            AddCone(mb, r * 0.92f, 0.02f, h + 0.04f, h + 0.2f + r * 0.2f, 12, false);
            return mb.Build("Mushroom");
        });

        /// <summary>Palm tree (tropical world). Sub-meshes: 0 trunk, 1 fronds.</summary>
        public static Mesh Palm(int variant) => Cached($"palm{variant}", () =>
        {
            var mb = new MeshBuilder();
            float lean = (Hash(variant, 3) - 0.5f) * 0.25f;
            mb.SubMesh = 0;
            for (int s = 0; s < 4; s++)
                AddCone(mb, 0.07f - s * 0.008f, 0.062f - s * 0.008f, s * 0.26f, (s + 1) * 0.26f, 7, true, 0f, new Vector3(lean * s * s * 0.25f, 0f, 0f));
            mb.SubMesh = 1;
            var top = new Vector3(lean * 9f * 0.25f, 1.04f, 0f);
            for (int i = 0; i < 6; i++)
            {
                float a = i / 6f * Mathf.PI * 2f + variant;
                AddIcosphere(mb, top + new Vector3(Mathf.Cos(a) * 0.24f, -0.06f, Mathf.Sin(a) * 0.24f), 0.15f, variant + i, 0.2f);
            }
            AddIcosphere(mb, top, 0.13f, variant, 0.1f);
            return mb.Build("Palm");
        });

        /// <summary>Cactus (desert world). Single sub-mesh.</summary>
        public static Mesh Cactus(int variant) => Cached($"cactus{variant}", () =>
        {
            var mb = new MeshBuilder();
            AddCone(mb, 0.1f, 0.085f, 0f, 0.8f, 8, false);
            AddIcosphere(mb, new Vector3(0, 0.8f, 0), 0.085f, variant, 0);
            float side = Hash(variant, 4) > 0.5f ? 1f : -1f;
            AddCone(mb, 0.06f, 0.05f, 0.32f, 0.55f, 6, false, 0f, new Vector3(0.2f * side, 0, 0));
            AddIcosphere(mb, new Vector3(0.2f * side, 0.55f, 0), 0.05f, variant, 0);
            return mb.Build("Cactus");
        });

        /// <summary>Faceted ice crystal cluster, about 1 unit tall.</summary>
        public static Mesh Crystal(int variant) => Cached($"crystal{variant}", () =>
        {
            var mb = new MeshBuilder();
            int shards = 3 + variant % 3;
            for (int s = 0; s < shards; s++)
            {
                float ang = s / (float)shards * Mathf.PI * 2f + Hash(variant, s);
                float tilt = 0.25f + Hash(s, variant) * 0.3f;
                float len = 0.6f + Hash(variant + 3, s) * 0.5f;
                float r = 0.12f + Hash(variant + 5, s) * 0.06f;
                Vector3 axis = new Vector3(Mathf.Cos(ang) * tilt, 1f, Mathf.Sin(ang) * tilt).normalized;
                AddShard(mb, new Vector3(Mathf.Cos(ang) * 0.08f, 0, Mathf.Sin(ang) * 0.08f), axis, len, r);
            }
            AddShard(mb, Vector3.zero, Vector3.up, 1f, 0.16f);
            return mb.Build("Crystal");
        });

        private static void AddShard(MeshBuilder mb, Vector3 basePos, Vector3 axis, float len, float r)
        {
            Vector3 side = Vector3.Cross(axis, Vector3.forward).sqrMagnitude > 0.01f ? Vector3.Cross(axis, Vector3.forward).normalized : Vector3.right;
            Vector3 side2 = Vector3.Cross(axis, side);
            const int n = 6;
            var ring = new Vector3[n];
            for (int i = 0; i < n; i++)
            {
                float a = i / (float)n * Mathf.PI * 2f;
                ring[i] = basePos + axis * len * 0.7f + (side * Mathf.Cos(a) + side2 * Mathf.Sin(a)) * r;
            }
            Vector3 tip = basePos + axis * len;
            Vector3 bottom = basePos - axis * 0.05f;
            for (int i = 0; i < n; i++)
            {
                Vector3 a = ring[i], b = ring[(i + 1) % n];
                Vector3 mid = (a + b) * 0.5f - (basePos + axis * len * 0.7f);
                mb.FlatTri(a, b, tip, mid + axis * 0.3f);
                mb.FlatTri(a, b, bottom, mid - axis * 0.1f);
            }
        }

        /// <summary>Small hut: sub-mesh 0 walls, 1 roof, 2 snow on roof (if snowy).</summary>
        public static Mesh Hut(bool snowy) => Cached($"hut{snowy}", () =>
        {
            var mb = new MeshBuilder();
            mb.SubMesh = 0;
            AddBox(mb, new Vector3(0, 0.25f, 0), new Vector3(0.8f, 0.5f, 0.65f));
            mb.SubMesh = 1;
            AddPrism(mb, 0.5f, 0.95f, 0.46f, 0.8f, 0f);
            if (snowy)
            {
                mb.SubMesh = 2;
                AddPrism(mb, 0.53f, 0.98f, 0.5f, 0.84f, 0.03f);
            }
            mb.SubMesh = 2;
            return mb.Build("Hut");
        });

        private static void AddPrism(MeshBuilder mb, float baseY, float ridgeY, float halfDepth, float halfWidth, float lift)
        {
            var l0 = new Vector3(-halfWidth, baseY + lift, -halfDepth);
            var l1 = new Vector3(-halfWidth, baseY + lift, halfDepth);
            var r0 = new Vector3(halfWidth, baseY + lift, -halfDepth);
            var r1 = new Vector3(halfWidth, baseY + lift, halfDepth);
            var t0 = new Vector3(0, ridgeY + lift, -halfDepth);
            var t1 = new Vector3(0, ridgeY + lift, halfDepth);
            mb.FlatTri(l0, l1, t1, new Vector3(-1, 1, 0));
            mb.FlatTri(l0, t1, t0, new Vector3(-1, 1, 0));
            mb.FlatTri(r0, t1, r1, new Vector3(1, 1, 0));
            mb.FlatTri(r0, t0, t1, new Vector3(1, 1, 0));
            mb.FlatTri(l0, t0, r0, Vector3.back);
            mb.FlatTri(l1, r1, t1, Vector3.forward);
        }

        public static void AddBox(MeshBuilder mb, Vector3 centre, Vector3 size)
        {
            Vector3 h = size * 0.5f;
            Vector3[] n = { Vector3.up, Vector3.down, Vector3.right, Vector3.left, Vector3.forward, Vector3.back };
            foreach (Vector3 f in n)
            {
                Vector3 u = Mathf.Abs(f.y) > 0.5f ? Vector3.right : Vector3.up;
                Vector3 v = Vector3.Cross(f, u);
                Vector3 c = centre + Vector3.Scale(f, h);
                Vector3 du = Vector3.Scale(u, h), dv = Vector3.Scale(v, h);
                int a = mb.Add(c - du - dv, f), b = mb.Add(c + du - dv, f), cc = mb.Add(c + du + dv, f), d = mb.Add(c - du + dv, f);
                mb.Quad(a, b, cc, d, f);
            }
        }

        /// <summary>Cone / frustum around the Y axis between y0 and y1.</summary>
        public static void AddCone(MeshBuilder mb, float r0, float r1, float y0, float y1, int sides, bool faceted, float rotation = 0f, Vector3 offset = default)
        {
            for (int i = 0; i < sides; i++)
            {
                float a0 = (i + rotation) / sides * Mathf.PI * 2f, a1 = (i + 1 + rotation) / sides * Mathf.PI * 2f;
                var d0 = new Vector3(Mathf.Cos(a0), 0, Mathf.Sin(a0));
                var d1 = new Vector3(Mathf.Cos(a1), 0, Mathf.Sin(a1));
                Vector3 p0 = offset + d0 * r0 + Vector3.up * y0, p1 = offset + d1 * r0 + Vector3.up * y0;
                Vector3 p2 = offset + d1 * r1 + Vector3.up * y1, p3 = offset + d0 * r1 + Vector3.up * y1;
                Vector3 outward = (d0 + d1).normalized + Vector3.up * ((r0 - r1) / Mathf.Max(0.01f, y1 - y0));
                if (faceted)
                {
                    mb.FlatTri(p0, p1, p2, outward);
                    if (r1 > 0.0001f) mb.FlatTri(p0, p2, p3, outward);
                }
                else
                {
                    float slope = (r0 - r1) / Mathf.Max(0.01f, y1 - y0);
                    int i0 = mb.Add(p0, d0 + Vector3.up * slope), i1 = mb.Add(p1, d1 + Vector3.up * slope);
                    int i2 = mb.Add(p2, d1 + Vector3.up * slope), i3 = mb.Add(p3, d0 + Vector3.up * slope);
                    mb.Quad(i0, i1, i2, i3, outward);
                }
                // bottom cap
                if (r0 > 0.0001f) mb.FlatTri(offset + Vector3.up * y0, p0, p1, Vector3.down);
            }
        }

        /// <summary>Low-poly faceted sphere (subdivided octahedron with jitter).</summary>
        public static void AddIcosphere(MeshBuilder mb, Vector3 centre, float radius, int variant, float jitter = 0.12f)
        {
            var dirs = new[] { Vector3.up, Vector3.down, Vector3.left, Vector3.right, Vector3.forward, Vector3.back };
            int[,] faces = { { 0, 3, 4 }, { 0, 4, 2 }, { 0, 2, 5 }, { 0, 5, 3 }, { 1, 4, 3 }, { 1, 2, 4 }, { 1, 5, 2 }, { 1, 3, 5 } };
            for (int f = 0; f < 8; f++)
            {
                Vector3 a = dirs[faces[f, 0]], b = dirs[faces[f, 1]], c = dirs[faces[f, 2]];
                Vector3 ab = (a + b).normalized, bc = (b + c).normalized, ca = (c + a).normalized;
                Vector3[][] tris = { new[] { a, ab, ca }, new[] { ab, b, bc }, new[] { ca, bc, c }, new[] { ab, bc, ca } };
                foreach (Vector3[] t in tris)
                {
                    Vector3 P(Vector3 d) => centre + d * radius * (1f + (Hash(variant + Mathf.RoundToInt(d.x * 10), Mathf.RoundToInt(d.y * 10) * 31 + Mathf.RoundToInt(d.z * 10)) - 0.5f) * jitter);
                    mb.FlatTri(P(t[0]), P(t[1]), P(t[2]), (t[0] + t[1] + t[2]));
                }
            }
        }

        public static Mesh Blob(int variant, float jitter = 0.18f) => Cached($"blob{variant}_{jitter:F2}", () =>
        {
            var mb = new MeshBuilder();
            AddIcosphere(mb, Vector3.zero, 0.5f, variant, jitter);
            return mb.Build("Blob");
        });

        // ------------------------------------------------------------------ Stars, flags, ribbons
        /// <summary>Five-point star, extruded, lying in XY facing -Z (for map node stars facing the camera).</summary>
        public static Mesh Star(float outer = 0.5f, float inner = 0.22f, float depth = 0.08f) => Cached($"star{outer:F2}_{inner:F2}", () =>
        {
            var mb = new MeshBuilder();
            const int points = 5;
            var pts = new Vector3[points * 2];
            for (int i = 0; i < points * 2; i++)
            {
                float a = Mathf.PI * 0.5f + i * Mathf.PI / points;
                float r = i % 2 == 0 ? outer : inner;
                pts[i] = new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r, 0);
            }
            var front = new Vector3(0, 0, -depth * 0.5f);
            var back = new Vector3(0, 0, depth * 0.5f);
            // "Pillow" star: outline at z = 0, raised centres front and back (faceted bevel look).
            for (int i = 0; i < pts.Length; i++)
            {
                Vector3 a = pts[i], b = pts[(i + 1) % pts.Length];
                mb.FlatTri(front, a, b, Vector3.back);
                mb.FlatTri(back, a, b, Vector3.forward);
            }
            return mb.Build("Star");
        });

        /// <summary>Flat ribbon following a polyline in XZ (the map trail). Not cached (unique per world).</summary>
        public static Mesh Ribbon(IList<Vector3> points, float width, float y = 0.02f)
        {
            var mb = new MeshBuilder();
            float dist = 0f;
            int prevL = -1, prevR = -1;
            for (int i = 0; i < points.Count; i++)
            {
                Vector3 fwd = i < points.Count - 1 ? points[i + 1] - points[i] : points[i] - points[i - 1];
                fwd.y = 0;
                fwd.Normalize();
                Vector3 right = new Vector3(fwd.z, 0, -fwd.x);
                if (i > 0) dist += Vector3.Distance(points[i], points[i - 1]);
                Vector3 p = new Vector3(points[i].x, y, points[i].z);
                int l = mb.Add(p - right * width * 0.5f, Vector3.up, new Vector2(0, dist));
                int r = mb.Add(p + right * width * 0.5f, Vector3.up, new Vector2(1, dist));
                if (prevL >= 0) mb.Quad(prevL, prevR, r, l, Vector3.up);
                prevL = l;
                prevR = r;
            }
            return mb.Build("Ribbon");
        }

        /// <summary>Big flat ground disc with gentle low-poly height noise outside <paramref name="flatRadius"/>.</summary>
        public static Mesh Ground(float radius, float flatRadius, int seed) => Cached($"ground{radius:F0}_{flatRadius:F0}_{seed}", () =>
        {
            var mb = new MeshBuilder();
            const int rings = 14, sectors = 36;
            var grid = new Vector3[rings + 1, sectors];
            for (int r = 0; r <= rings; r++)
            {
                float t = r / (float)rings;
                float rad = Mathf.Lerp(0f, radius, t * t);
                for (int s = 0; s < sectors; s++)
                {
                    float a = (s + (r % 2) * 0.5f) / sectors * Mathf.PI * 2f;
                    float h = rad > flatRadius ? (Hash(seed + r, s) - 0.3f) * Mathf.Min(3f, (rad - flatRadius) * 0.08f) : 0f;
                    grid[r, s] = new Vector3(Mathf.Cos(a) * rad, h, Mathf.Sin(a) * rad);
                }
            }
            for (int r = 0; r < rings; r++)
                for (int s = 0; s < sectors; s++)
                {
                    int s1 = (s + 1) % sectors;
                    mb.FlatTri(grid[r, s], grid[r + 1, s], grid[r + 1, s1], Vector3.up);
                    if (r > 0) mb.FlatTri(grid[r, s], grid[r + 1, s1], grid[r, s1], Vector3.up);
                }
            return mb.Build("Ground");
        });

        /// <summary>Inward-facing sphere with a vertical vertex-color gradient (rendered with an unlit vertex-color shader).</summary>
        public static Mesh SkyDome(Color top, Color horizon, Color bottom)
        {
            var mb = new MeshBuilder();
            const int lat = 16, lon = 24;
            var idx = new int[lat + 1, lon + 1];
            for (int i = 0; i <= lat; i++)
            {
                float v = i / (float)lat;
                float phi = Mathf.Lerp(-Mathf.PI * 0.5f, Mathf.PI * 0.5f, v);
                float y = Mathf.Sin(phi);
                Color c = y >= 0f ? Color.Lerp(horizon, top, Mathf.Pow(y, 0.6f)) : Color.Lerp(horizon, bottom, Mathf.Clamp01(-y * 3f));
                mb.VertexColor = c;
                for (int j = 0; j <= lon; j++)
                {
                    float th = j / (float)lon * Mathf.PI * 2f;
                    var p = new Vector3(Mathf.Cos(phi) * Mathf.Cos(th), y, Mathf.Cos(phi) * Mathf.Sin(th));
                    idx[i, j] = mb.Add(p, -p, new Vector2(j / (float)lon, v));
                }
            }
            for (int i = 0; i < lat; i++)
                for (int j = 0; j < lon; j++)
                {
                    Vector3 centre = (mb.Vertices[idx[i, j]] + mb.Vertices[idx[i + 1, j + 1]]) * 0.5f;
                    mb.Quad(idx[i, j], idx[i, j + 1], idx[i + 1, j + 1], idx[i + 1, j], -centre);
                }
            return mb.Build("SkyDome");
        }

        public static Mesh Quad() => Cached("quad", () =>
        {
            var mb = new MeshBuilder();
            int a = mb.Add(new Vector3(-0.5f, -0.5f, 0f), Vector3.back, new Vector2(0f, 0f));
            int b = mb.Add(new Vector3(-0.5f, 0.5f, 0f), Vector3.back, new Vector2(0f, 1f));
            int c = mb.Add(new Vector3(0.5f, 0.5f, 0f), Vector3.back, new Vector2(1f, 1f));
            int d = mb.Add(new Vector3(0.5f, -0.5f, 0f), Vector3.back, new Vector2(1f, 0f));
            mb.Quad(a, b, c, d, Vector3.back);
            return mb.Build("Quad");
        });

        /// <summary>Unit quad lying flat in XZ facing up.</summary>
        public static Mesh FlatQuad() => Cached("flatquad", () =>
        {
            var mb = new MeshBuilder();
            int a = mb.Add(new Vector3(-0.5f, 0f, -0.5f), Vector3.up, new Vector2(0f, 0f));
            int b = mb.Add(new Vector3(-0.5f, 0f, 0.5f), Vector3.up, new Vector2(0f, 1f));
            int c = mb.Add(new Vector3(0.5f, 0f, 0.5f), Vector3.up, new Vector2(1f, 1f));
            int d = mb.Add(new Vector3(0.5f, 0f, -0.5f), Vector3.up, new Vector2(1f, 0f));
            mb.Quad(a, b, c, d, Vector3.up);
            return mb.Build("FlatQuad");
        });
    }
}
