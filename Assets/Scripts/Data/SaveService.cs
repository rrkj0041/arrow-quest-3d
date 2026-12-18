using UnityEngine;

namespace ArrowQuest.Data
{
    /// <summary>
    /// Owns the live <see cref="PlayerData"/> and decides when to write it: changes mark the
    /// data dirty and it is flushed shortly after, plus on pause/quit (Android may kill a
    /// backgrounded app without calling OnApplicationQuit).
    /// </summary>
    public sealed class SaveService : MonoBehaviour
    {
        private SaveSystem _saveSystem;
        private bool _dirty;
        private float _dirtySince;
        private const float FlushDelay = 0.75f;

        public PlayerData Data { get; private set; }

        public void Initialize(ISaveStorage storage)
        {
            _saveSystem = new SaveSystem(storage);
            Data = _saveSystem.Load();
            if (_saveSystem.LastLoadSource == LoadSource.Backup)
                Debug.LogWarning("[ArrowQuest] " + _saveSystem.LastError);
            Debug.Log($"[ArrowQuest] Save loaded from {_saveSystem.LastLoadSource}: {SaveSystem.Describe(Data)}");
            if (_saveSystem.LastLoadSource == LoadSource.NewPlayer) SaveNow();
        }

        /// <summary>Swaps in a new profile (progress reset). The caller reloads the scene afterwards.</summary>
        public void Replace(PlayerData data)
        {
            Data = data ?? SaveSystem.CreateNew();
            _dirty = true;
        }

        public void MarkDirty()
        {
            if (!_dirty) _dirtySince = Time.unscaledTime;
            _dirty = true;
        }

        public void SaveNow()
        {
            if (Data == null || _saveSystem == null) return;
            if (!_saveSystem.Save(Data)) Debug.LogError("[ArrowQuest] Save failed: " + _saveSystem.LastError);
            _dirty = false;
        }

        /// <summary>The current profile as checksummed save text (cloud upload).</summary>
        public string ExportText() => SaveSystem.Export(Data);

        /// <summary>Reads save text from the cloud; false if it is damaged or from a newer version.</summary>
        public bool TryImport(string text, out PlayerData data) => _saveSystem.TryImport(text, out data);

        private void Update()
        {
            if (_dirty && Time.unscaledTime - _dirtySince > FlushDelay) SaveNow();
        }

        private void OnApplicationPause(bool paused)
        {
            if (paused && _dirty) SaveNow();
        }

        private void OnApplicationQuit()
        {
            if (_dirty) SaveNow();
        }
    }
}
