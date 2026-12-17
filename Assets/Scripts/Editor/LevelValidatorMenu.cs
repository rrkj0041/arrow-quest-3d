using System.Diagnostics;
using System.Text;
using ArrowQuest.Data;
using ArrowQuest.Generation;
using ArrowQuest.Progression;
using ArrowQuest.Puzzle;
using UnityEditor;
using Debug = UnityEngine.Debug;

namespace ArrowQuest.EditorTools
{
    /// <summary>Editor tools: validate every level (solvable, no impossible boards) and preview one.</summary>
    public static class LevelValidatorMenu
    {
        [MenuItem("Arrow Quest/Validate All Levels", priority = 40)]
        public static void ValidateAll()
        {
            var sw = Stopwatch.StartNew();
            var rules = PuzzleRules.Baseline();
            int bad = 0;
            var sb = new StringBuilder();
            foreach (LevelDefinition def in LevelDatabase.LoadOrDefault())
            {
                BoardState board = def.CreateBoard(rules);
                ValidationReport r = PuzzleValidator.Validate(board, rules);
                if (!r.IsValid)
                {
                    bad++;
                    sb.AppendLine($"Level {def.Number}: {string.Join("; ", r.Errors)}");
                }
            }
            if (bad == 0) Debug.Log($"[ArrowQuest] All levels valid ({sw.ElapsedMilliseconds} ms).");
            else Debug.LogError($"[ArrowQuest] {bad} invalid level(s):\n{sb}");
        }

        /// <summary>Command-line: -executeMethod ArrowQuest.EditorTools.LevelValidatorMenu.ValidateAllBatch</summary>
        public static void ValidateAllBatch()
        {
            ValidateAll();
            EditorApplication.Exit(0);
        }

        [MenuItem("Arrow Quest/Log Level 1-10 Layouts", priority = 41)]
        public static void LogLayouts()
        {
            var rules = PuzzleRules.Baseline();
            for (int n = 1; n <= 10; n++)
            {
                LevelDefinition def = LevelCatalog.Build(n);
                BoardState b = def.CreateBoard(rules);
                Debug.Log($"Level {n} ({def.Tier}) {b.Width}x{b.Height}, {b.ArrowCount} arrows\n{b}");
            }
        }
    }
}
