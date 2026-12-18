using System;

namespace ArrowQuest.Data
{
    /// <summary>Player-facing settings, persisted inside <see cref="PlayerData"/>.</summary>
    [Serializable]
    public sealed class GameSettingsData
    {
        public bool MusicOn = true;
        public bool SoundOn = true;
        public bool VibrationOn = true;
        public string Language = "en";
        public float MusicVolume = 0.6f;
        public float SfxVolume = 0.9f;
        /// <summary>Colourblind-friendly palette and a different head shape per arrow colour.</summary>
        public bool ColorblindMode;
        /// <summary>Movable arrows glow after 20 seconds without a tap.</summary>
        public bool IdleHints = true;
        /// <summary>Player chose to sync progress with Google Play Games.</summary>
        public bool CloudSave;

        public GameSettingsData Clone() => (GameSettingsData)MemberwiseClone();
    }
}
