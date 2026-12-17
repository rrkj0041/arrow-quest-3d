using UnityEngine;

namespace ArrowQuest.Audio
{
    /// <summary>Mixing defaults for the AudioManager (editable ScriptableObject).</summary>
    [CreateAssetMenu(fileName = "SoundSettings", menuName = "Arrow Quest/Sound Settings")]
    public sealed class SoundSettings : ScriptableObject
    {
        public const string ResourcePath = "ArrowQuest/SoundSettings";

        [Range(0f, 1f)] public float MasterSfxVolume = 0.85f;
        [Range(0f, 1f)] public float MasterMusicVolume = 0.45f;
        [Range(0f, 0.3f)] public float PitchVariation = 0.06f;
        [Tooltip("Simultaneous one-shot voices.")]
        [Range(2, 16)] public int Voices = 8;
        [Tooltip("Same sound can't retrigger faster than this (prevents ear-splitting stacks).")]
        public float MinRetriggerSeconds = 0.04f;

        public static SoundSettings LoadOrDefault()
        {
            var s = Resources.Load<SoundSettings>(ResourcePath);
            return s != null ? s : CreateInstance<SoundSettings>();
        }
    }
}
