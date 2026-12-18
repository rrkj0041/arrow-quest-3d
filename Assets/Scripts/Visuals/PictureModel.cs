using System.Collections.Generic;
using ArrowQuest.Snake;
using UnityEngine;

namespace ArrowQuest.Visuals
{
    /// <summary>
    /// Turns a level's hidden picture into a solid, puffy 3D model (like an inflated balloon or a
    /// glossy toy): a smooth height field that rises from the outline in a rounded curve and is
    /// flat-ish in the middle. Heights come from a signed distance to the outline and are blurred,
    /// so the outline is smooth instead of stair-stepped. Centred on the origin, lying flat (top
    /// facing +Y), <paramref name="size"/> units across, matching the board.
    /// </summary>
    public static class PictureModel
    {
        public static Mesh Build(SnakeLevel lv, float size, float height)
        {
            int res = Mathf.Clamp(lv.N * 5, 96, 160);
            var inside = new bool[res, res];
            for (int j = 0; j < res; j++)
                for (int i = 0; i < res; i++)
                    inside[i, j] = lv.PictureAt((i + .5) / res * 2 - 1, (j + .5) / res * 2 - 1);

            int[,] dIn = Chamfer(inside, res, true);
            int[,] dOut = Chamfer(inside, res, false);
            int dmax = 1;
            foreach (int v in dIn) if (v > dmax) dmax = v;

            // Signed distance per cell, in cells (+ inside, - outside).
            var sd = new float[res, res];
            for (int j = 0; j < res; j++)
                for (int i = 0; i < res; i++)
                    sd[i, j] = inside[i, j] ? dIn[i, j] / 3f - 0.5f : -(dOut[i, j] / 3f - 0.5f);

            // Vertex heights: a quarter-circle profile from the outline up to a soft plateau.
            float cap = Mathf.Max(4f, dmax / 3f * 0.5f);
            var h = new float[res + 1, res + 1];
            for (int j = 0; j <= res; j++)
                for (int i = 0; i <= res; i++)
                {
                    float s = 0f; int c = 0;
                    for (int dj = -1; dj <= 0; dj++)
                        for (int di = -1; di <= 0; di++)
                        {
                            int ci = Mathf.Clamp(i + di, 0, res - 1), cj = Mathf.Clamp(j + dj, 0, res - 1);
                            s += sd[ci, cj]; c++;
                        }
                    float d = s / c + 0.5f; // 0 on the outline
                    if (d <= 0f) { h[i, j] = 0f; continue; }
                    float t = Mathf.Clamp01(d / cap);
                    h[i, j] = height * Mathf.Sqrt(1f - (1f - t) * (1f - t));
                }
            // Two light blur passes round off the remaining grid steps.
            for (int pass = 0; pass < 2; pass++) h = Blur(h, res + 1);

            float cell = size / res, half = size * 0.5f;
            var verts = new List<Vector3>((res + 1) * (res + 1));
            var tris = new List<int>();
            var index = new int[res + 1, res + 1];
            for (int j = 0; j <= res; j++)
                for (int i = 0; i <= res; i++)
                {
                    index[i, j] = verts.Count;
                    // Picture row j = 0 is the top of the board (+Z), like the flat picture texture.
                    verts.Add(new Vector3(-half + i * cell, h[i, j], half - j * cell));
                }
            const float eps = 0.002f;
            SmoothRim(verts, index, h, res + 1, eps);
            for (int j = 0; j < res; j++)
                for (int i = 0; i < res; i++)
                {
                    if (h[i, j] < eps && h[i + 1, j] < eps && h[i + 1, j + 1] < eps && h[i, j + 1] < eps) continue;
                    int a = index[i, j], b = index[i + 1, j], c = index[i + 1, j + 1], e = index[i, j + 1];
                    // Seen from above (+Y), clockwise = front face in Unity.
                    tris.Add(a); tris.Add(b); tris.Add(c);
                    tris.Add(a); tris.Add(c); tris.Add(e);
                }

            var m = new Mesh { name = "PictureModel" };
            if (verts.Count > 65000) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            m.SetVertices(verts);
            m.SetTriangles(tris, 0);
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        /// <summary>Chamfer (3-4) distance to the nearest cell of the other kind, for cells where inside == wantInside.</summary>
        private static int[,] Chamfer(bool[,] inside, int res, bool wantInside)
        {
            const int Big = 1 << 20;
            var d = new int[res, res];
            for (int j = 0; j < res; j++)
                for (int i = 0; i < res; i++)
                    d[i, j] = inside[i, j] == wantInside ? Big : 0;
            for (int j = 0; j < res; j++)
                for (int i = 0; i < res; i++)
                {
                    if (d[i, j] == 0) continue;
                    int best = d[i, j];
                    if (wantInside && (i == 0 || j == 0)) best = Mathf.Min(best, 3);
                    if (i > 0) best = Mathf.Min(best, d[i - 1, j] + 3);
                    if (j > 0) best = Mathf.Min(best, d[i, j - 1] + 3);
                    if (i > 0 && j > 0) best = Mathf.Min(best, d[i - 1, j - 1] + 4);
                    if (i + 1 < res && j > 0) best = Mathf.Min(best, d[i + 1, j - 1] + 4);
                    d[i, j] = best;
                }
            for (int j = res - 1; j >= 0; j--)
                for (int i = res - 1; i >= 0; i--)
                {
                    if (d[i, j] == 0) continue;
                    int best = d[i, j];
                    if (wantInside && (i == res - 1 || j == res - 1)) best = Mathf.Min(best, 3);
                    if (i + 1 < res) best = Mathf.Min(best, d[i + 1, j] + 3);
                    if (j + 1 < res) best = Mathf.Min(best, d[i, j + 1] + 3);
                    if (i + 1 < res && j + 1 < res) best = Mathf.Min(best, d[i + 1, j + 1] + 4);
                    if (i > 0 && j + 1 < res) best = Mathf.Min(best, d[i - 1, j + 1] + 4);
                    d[i, j] = best;
                }
            for (int j = 0; j < res; j++)
                for (int i = 0; i < res; i++)
                    if (d[i, j] >= Big) d[i, j] = 3 * res;
            return d;
        }

        /// <summary>
        /// The flat rim vertices (height 0, next to a raised one) sit on the grid, so the outline is
        /// a staircase. A few passes of averaging each rim vertex with its rim neighbours slide them
        /// along the outline into a smooth curve. Heights are not touched.
        /// </summary>
        private static void SmoothRim(List<Vector3> verts, int[,] index, float[,] h, int n, float eps)
        {
            var rim = new bool[n, n];
            for (int j = 0; j < n; j++)
                for (int i = 0; i < n; i++)
                {
                    if (h[i, j] >= eps) continue;
                    for (int dj = -1; dj <= 1 && !rim[i, j]; dj++)
                        for (int di = -1; di <= 1; di++)
                        {
                            int x = i + di, y = j + dj;
                            if (x >= 0 && y >= 0 && x < n && y < n && h[x, y] >= eps) { rim[i, j] = true; break; }
                        }
                }
            var pos = new Vector3[n, n];
            for (int pass = 0; pass < 4; pass++)
            {
                for (int j = 0; j < n; j++)
                    for (int i = 0; i < n; i++)
                    {
                        Vector3 p = verts[index[i, j]];
                        if (!rim[i, j]) { pos[i, j] = p; continue; }
                        Vector3 s = p; int c = 1;
                        for (int dj = -1; dj <= 1; dj++)
                            for (int di = -1; di <= 1; di++)
                            {
                                int x = i + di, y = j + dj;
                                if ((di == 0 && dj == 0) || x < 0 || y < 0 || x >= n || y >= n || !rim[x, y]) continue;
                                s += verts[index[x, y]]; c++;
                            }
                        pos[i, j] = s / c;
                    }
                for (int j = 0; j < n; j++)
                    for (int i = 0; i < n; i++)
                        verts[index[i, j]] = pos[i, j];
            }
        }

        private static float[,] Blur(float[,] h, int n)
        {
            var o = new float[n, n];
            for (int j = 0; j < n; j++)
                for (int i = 0; i < n; i++)
                {
                    float s = 0f, w = 0f;
                    for (int dj = -1; dj <= 1; dj++)
                        for (int di = -1; di <= 1; di++)
                        {
                            int x = i + di, y = j + dj;
                            if (x < 0 || y < 0 || x >= n || y >= n) continue;
                            float k = (di == 0 ? 2f : 1f) * (dj == 0 ? 2f : 1f);
                            s += h[x, y] * k; w += k;
                        }
                    o[i, j] = s / w;
                }
            return o;
        }
    }
}
