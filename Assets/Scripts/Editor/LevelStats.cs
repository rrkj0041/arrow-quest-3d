using UnityEditor;
using UnityEngine;
using ArrowQuest.Snake;

namespace ArrowQuest.EditorTools
{
    public static class LevelStats
    {
        public static void Print()
        {
            foreach (int lv in new[] { 30, 735, 845, 995 })
            {
                SnakeLevel l = SnakeGenerator.Generate(lv);
                Debug.Log($"[LevelStats] level {lv}: board {l.N}x{l.N}, arrows {l.Pieces.Count}, picture {l.PictureName}, solvable {SnakeBoard.Solvable(l)}");
            }
        }
    }
}
