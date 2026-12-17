using System.Collections.Generic;
using ArrowQuest.Progression;
using UnityEngine;

namespace ArrowQuest.Data
{
    /// <summary>
    /// ScriptableObject holding all level configurations (grid size, arrow count, seed, move
    /// limit, star slack, rewards). Created from <see cref="LevelCatalog"/> by the editor
    /// setup and editable in the Inspector; the editor menu "Arrow Quest > Validate All Levels"
    /// re-checks every entry. If the asset is missing, the code catalog is used.
    /// </summary>
    [CreateAssetMenu(fileName = "LevelDatabase", menuName = "Arrow Quest/Level Database")]
    public sealed class LevelDatabase : ScriptableObject
    {
        public const string ResourcePath = "ArrowQuest/LevelDatabase";

        public List<LevelDefinition> Levels = new List<LevelDefinition>();

        public static List<LevelDefinition> LoadOrDefault()
        {
            var db = Resources.Load<LevelDatabase>(ResourcePath);
            if (db != null && db.Levels != null && db.Levels.Count >= LevelCatalog.LevelsPerWorld) return db.Levels;
            return LevelCatalog.BuildAll();
        }
    }
}
