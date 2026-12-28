using UnityEditor;
using UnityEngine;
using ArrowQuest.Snake;

namespace ArrowQuest.EditorTools
{
    public static class LevelStats
    {
        /// <summary>Fill and solve check for levels 1..300, with and without object silhouettes.</summary>
        public static void Fill()
        {
            foreach (bool masks in new[] { false, true })
            {
                ShapeLibrary.UseObjectMasks = masks;
                int bad = 0, objs = 0; double fillSum = 0, objFill = 0; int cnt = 0;
                for (int lv = 1; lv <= 300; lv++)
                {
                    SnakeLevel l = SnakeGenerator.Generate(lv);
                    int cells = 0, covered = 0;
                    foreach (bool b in l.Mask) if (b) cells++;
                    foreach (var p in l.Pieces) covered += p.Cells.Count;
                    double fill = (double)cells / (l.N * l.N);
                    bool ok = SnakeBoard.Solvable(l);
                    if (!ok) bad++;
                    fillSum += fill; cnt++;
                    if (masks && ObjectMasks.Data.ContainsKey(l.PictureName)) { objs++; objFill += fill; if (lv <= 12 || lv % 40 == 0) Debug.Log($"[Fill] L{lv} {l.PictureName} N={l.N} shapeFill={fill:P0} arrowCover={(double)covered / Mathf.Max(1, cells):P0} solvable={ok}"); }
                    else if (!masks && lv <= 6) Debug.Log($"[Fill] old L{lv} {l.PictureName} N={l.N} shapeFill={fill:P0} arrowCover={(double)covered / Mathf.Max(1, cells):P0} solvable={ok}");
                }
                Debug.Log($"[Fill] masks={masks}: avg shape fill {fillSum / cnt:P0}, object levels {objs} (avg fill {(objs > 0 ? objFill / objs : 0):P0}), unsolvable {bad} of {cnt}");
            }
            ShapeLibrary.UseObjectMasks = false;
        }

        public static void Print()
        {
            for (int i = 0; i < SnakeGenerator.MegaCount; i++)
            {
                var sw = System.Diagnostics.Stopwatch.StartNew();
                SnakeLevel l = SnakeGenerator.GenerateMega(i);
                long gen = sw.ElapsedMilliseconds;
                bool ok = SnakeBoard.Solvable(l);
                Debug.Log($"[LevelStats] mega {i}: board {l.N}x{l.N}, arrows {l.Pieces.Count}, picture {l.PictureName}, gen {gen} ms, solvable {ok} ({sw.ElapsedMilliseconds} ms total)");
            }
            foreach (int lv in new[] { 845 })
            {
                SnakeLevel l = SnakeGenerator.Generate(lv);
                Debug.Log($"[LevelStats] level {lv}: board {l.N}x{l.N}, arrows {l.Pieces.Count}, picture {l.PictureName}, solvable {SnakeBoard.Solvable(l)}");
            }
        }
    }
}
