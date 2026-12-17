using ArrowQuest.Economy;
using ArrowQuest.Monetization;
using ArrowQuest.Puzzle;
using UnityEngine;

namespace ArrowQuest.Data
{
    /// <summary>Global tunables (performance, rules, economy, ads frequency). Editable asset in Resources/ArrowQuest.</summary>
    [CreateAssetMenu(fileName = "GameConfig", menuName = "Arrow Quest/Game Config")]
    public sealed class GameConfig : ScriptableObject
    {
        public const string ResourcePath = "ArrowQuest/GameConfig";

        [Header("Performance")]
        public int TargetFrameRate = 60;
        public bool EnableShadows = true;
        [Range(0, 400)] public int MaxSnowParticles = 220;

        [Header("Gameplay")]
        public PuzzleRules Rules = new PuzzleRules();
        [Tooltip("Arrow travel speed in cells per second.")]
        public float ArrowSpeed = 14f;
        public bool TutorialEnabled = true;

        [Header("Economy")]
        public EconomyConfig Economy = new EconomyConfig();

        [Header("Ads")]
        public AdFrequencyConfig AdFrequency = new AdFrequencyConfig();

        public static GameConfig LoadOrDefault()
        {
            var c = Resources.Load<GameConfig>(ResourcePath);
            return c != null ? c : CreateInstance<GameConfig>();
        }
    }
}
