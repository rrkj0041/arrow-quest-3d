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

        public GameSettingsData Clone() => (GameSettingsData)MemberwiseClone();
    }
}
