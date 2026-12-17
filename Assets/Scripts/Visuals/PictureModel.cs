using System.Collections.Generic;
using ArrowQuest.Snake;
using UnityEngine;

namespace ArrowQuest.Visuals
{
    /// <summary>
    /// Turns a level's hidden picture into a solid, puffy 3D model (like a glossy toy or a cookie):
    /// a height field that rises towards the middle of the shape, plus darker side walls along the
    /// outline. Submesh 0 is the top, submesh 1 the sides. Centred on the origin, lying flat
    /// (top facing +Y), <paramref name="size"/> units across, matching the board.
    /// </summary>
    public static class PictureModel
    {
        public static Mesh Build(SnakeLevel lv, float size, float height)
        {
            int res = Mathf.Clamp(lv.N * 3, 60, 120);
            var inside = new bool[res, res];
            for (int j = 0; j < res; j++)
                for (int i = 0; i < res; i++)
                    inside[i, j] = lv.PictureAt((i + .5) / res * 2 - 1, (j + .5) / res * 2 - 1);

            // Distance (in cells) to the outline: a 2-pass chamfer transform.
            const int Big = 1 << 20;
            var d = new int[res, res];
            for (int j = 0; j < res; j++)
                for (int i = 0; i < res; i++)
                {
                    if (!inside[i, j]) { d[i, j] = 0; continue; }
                    int best = Big;
                    if (i == 0 || j == 0) best = 3;
                    else
                    {
                        best = Mathf.Min(best, d[i - 1, j] + 3);
                        best = Mathf.Min(best, d[i, j - 1] + 3);
                        best = Mathf.Min(best, d[i - 1, j - 1] + 4);
                        if (i + 1 < res) best = Mathf.Min(best, d[i + 1, j - 1] + 4);
                    }
                    d[i, j] = best;
                }
            int dmax = 1;
            for (int j = res - 1; j >= 0; j--)
                for (int i = res - 1; i >= 0; i--)
                {
                    if (!inside[i, j]) continue;
                    int best = d[i, j];
                    if (i == res - 1 || j == res - 1) best = Mathf.Min(best, 3);
                    else
                    {
                        best = Mathf.Min(best, d[i + 1, j] + 3);
                        best = Mathf.Min(best, d[i, j + 1] + 3);
                        best = Mathf.Min(best, d[i + 1, j + 1] + 4);
                        if (i > 0) best = Mathf.Min(best, d[i - 1, j + 1] + 4);
                    }
                    d[i, j] = best;
                    if (best > dmax) dmax = best;
                }

            // Cell heights: a rounded "pillow" profile, flat-ish on top.
            float cap = Mathf.Max(6f, dmax * 0.55f);
            var hCell = new float[res, res];
            for (int j = 0; j < res; j++)
                for (int i = 0; i < res; i++)
                    if (inside[i, j])
                    {
                        float k = Mathf.Clamp01(d[i, j] / cap);
                        hCell[i, j] = height * (0.38f + 0.62f * Mathf.Sqrt(k * (2f - k)));
                    }

            float cell = size / res, half = size * 0.5f;
            // Picture row j = 0 is the top of the board (+Z), like the flat picture texture.
            Vector3 Pos(int i, int j, float y) => new Vector3(-half + i * cell, y, half - j * cell);

            var verts = new List<Vector3>();
            var top = new List<int>();
            var sides = new List<int>();
            var vIndex = new int[res + 1, res + 1];
            for (int j = 0; j <= res; j++)
                for (int i = 0; i <= res; i++)
                {
                    float sum = 0f; int cnt = 0;
                    for (int dj = -1; dj <= 0; dj++)
                        for (int di = -1; di <= 0; di++)
                        {
                            int ci = i + di, cj = j + dj;
                            if (ci < 0 || cj < 0 || ci >= res || cj >= res || !inside[ci, cj]) continue;
                            sum += hCell[ci, cj]; cnt++;
                        }
                    if (cnt == 0) { vIndex[i, j] = -1; continue; }
                    vIndex[i, j] = verts.Count;
                    verts.Add(Pos(i, j, sum / cnt));
                }

            for (int j = 0; j < res; j++)
                for (int i = 0; i < res; i++)
                {
                    if (!inside[i, j]) continue;
                    int a = vIndex[i, j], b = vIndex[i + 1, j], c = vIndex[i + 1, j + 1], e = vIndex[i, j + 1];
                    // Seen from above (+Y), clockwise: a (top-left) -> b (top-right) -> c -> e.
                    top.Add(a); top.Add(b); top.Add(c);
                    top.Add(a); top.Add(c); top.Add(e);

                    // Side walls where the neighbour is outside the picture (own vertices: hard edge).
                    if (j == 0 || !inside[i, j - 1]) Wall(verts, sides, verts[a], verts[b]);
                    if (i == res - 1 || !inside[i + 1, j]) Wall(verts, sides, verts[b], verts[c]);
                    if (j == res - 1 || !inside[i, j + 1]) Wall(verts, sides, verts[c], verts[e]);
                    if (i == 0 || !inside[i - 1, j]) Wall(verts, sides, verts[e], verts[a]);
                }

            var m = new Mesh { name = "PictureModel" };
            if (verts.Count > 65000) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            m.SetVertices(verts);
            m.subMeshCount = 2;
            m.SetTriangles(top, 0);
            m.SetTriangles(sides, 1);
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        /// <summary>A vertical quad from the top edge p -> q down to y = 0, facing outwards.</summary>
        private static void Wall(List<Vector3> verts, List<int> tris, Vector3 p, Vector3 q)
        {
            int o = verts.Count;
            verts.Add(p);
            verts.Add(q);
            verts.Add(new Vector3(q.x, 0f, q.z));
            verts.Add(new Vector3(p.x, 0f, p.z));
            // The top walks clockwise seen from above, so the outside is on the left of p -> q;
            // seen from outside, p -> q -> q0 is clockwise.
            tris.Add(o); tris.Add(o + 1); tris.Add(o + 2);
            tris.Add(o); tris.Add(o + 2); tris.Add(o + 3);
        }
    }
}
