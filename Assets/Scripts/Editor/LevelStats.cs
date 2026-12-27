using UnityEditor;
using UnityEngine;
using ArrowQuest.Snake;

namespace ArrowQuest.EditorTools
{
    public static class LevelStats
    {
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
