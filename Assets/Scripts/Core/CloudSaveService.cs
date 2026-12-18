using System;
using System.Text;
using ArrowQuest.Data;
using UnityEngine;
#if SLINQO_PLAY_GAMES && UNITY_ANDROID
using GooglePlayGames;
using GooglePlayGames.BasicApi;
using GooglePlayGames.BasicApi.SavedGame;
#endif

namespace ArrowQuest.Core
{
    /// <summary>Where cloud saves go. Only Google Play Games for now.</summary>
    public interface ICloudSaveProvider
    {
        bool IsAvailable { get; }
        bool IsSignedIn { get; }
        /// <summary>silent = try without UI (on boot); otherwise show the sign-in prompt.</summary>
        void SignIn(bool silent, Action<bool> done);
        void Load(Action<bool, string> done);
        void Save(string text, Action<bool> done);
    }

    /// <summary>Used when the Play Games plugin is not in the build.</summary>
    public sealed class NoCloudProvider : ICloudSaveProvider
    {
        public bool IsAvailable => false;
        public bool IsSignedIn => false;
        public void SignIn(bool silent, Action<bool> done) => done?.Invoke(false);
        public void Load(Action<bool, string> done) => done?.Invoke(false, null);
        public void Save(string text, Action<bool> done) => done?.Invoke(false);
    }

#if SLINQO_PLAY_GAMES && UNITY_ANDROID
    /// <summary>
    /// Google Play Games Services saved game (one slot). Compiled only when the Play Games plugin
    /// for Unity (v2) is imported and SLINQO_PLAY_GAMES is set in Player Settings > Scripting Define Symbols.
    /// </summary>
    public sealed class PlayGamesCloudProvider : ICloudSaveProvider
    {
        private const string SlotName = "slinqo_progress";
        private bool _activated;

        public bool IsAvailable => true;
        public bool IsSignedIn => PlayGamesPlatform.Instance != null && PlayGamesPlatform.Instance.IsAuthenticated();

        public void SignIn(bool silent, Action<bool> done)
        {
            if (!_activated) { PlayGamesPlatform.Activate(); _activated = true; }
            Action<SignInStatus> cb = status => done?.Invoke(status == SignInStatus.Success);
            if (silent) PlayGamesPlatform.Instance.Authenticate(cb);
            else PlayGamesPlatform.Instance.ManuallyAuthenticate(cb);
        }

        private void Open(Action<ISavedGameMetadata> then, Action fail)
        {
            ISavedGameClient client = PlayGamesPlatform.Instance.SavedGame;
            client.OpenWithAutomaticConflictResolution(SlotName, DataSource.ReadCacheOrNetwork,
                ConflictResolutionStrategy.UseLongestPlaytime, (status, meta) =>
                {
                    if (status == SavedGameRequestStatus.Success) then(meta);
                    else fail();
                });
        }

        public void Load(Action<bool, string> done)
        {
            if (!IsSignedIn) { done?.Invoke(false, null); return; }
            Open(meta => PlayGamesPlatform.Instance.SavedGame.ReadBinaryData(meta, (status, bytes) =>
            {
                bool ok = status == SavedGameRequestStatus.Success;
                done?.Invoke(ok, ok && bytes != null && bytes.Length > 0 ? Encoding.UTF8.GetString(bytes) : null);
            }), () => done?.Invoke(false, null));
        }

        public void Save(string text, Action<bool> done)
        {
            if (!IsSignedIn) { done?.Invoke(false); return; }
            byte[] bytes = Encoding.UTF8.GetBytes(text);
            Open(meta =>
            {
                SavedGameMetadataUpdate update = new SavedGameMetadataUpdate.Builder()
                    .WithUpdatedDescription("Slinqo 3D progress " + DateTime.Now.ToString("yyyy-MM-dd HH:mm"))
                    .WithUpdatedPlayedTime(meta.TotalTimePlayed + TimeSpan.FromMinutes(1))
                    .Build();
                PlayGamesPlatform.Instance.SavedGame.CommitUpdate(meta, update, bytes, (status, _) => done?.Invoke(status == SavedGameRequestStatus.Success));
            }, () => done?.Invoke(false));
        }
    }
#endif

    /// <summary>
    /// Keeps the progress in the cloud (Google Play Games saved games) when the player turned it on:
    /// silent sign-in on start, then the cloud copy is compared with the phone's (more progress
    /// wins, see <see cref="CloudSaveMerge"/>); after that every finished level uploads a copy.
    /// </summary>
    public sealed class CloudSaveService : MonoBehaviour
    {
        private SaveService _save;
        private GameManager _game;
        private ICloudSaveProvider _provider;
        private float _uploadAt = -1f;
        private bool _busy;

        public bool IsAvailable => _provider.IsAvailable;
        public bool IsSignedIn => _provider.IsSignedIn;
        public bool Enabled => _save.Data.Settings.CloudSave;
        public string Status { get; private set; } = "";

        public void Initialize(SaveService save, GameManager game)
        {
            _save = save;
            _game = game;
#if SLINQO_PLAY_GAMES && UNITY_ANDROID && !UNITY_EDITOR
            _provider = new PlayGamesCloudProvider();
#else
            _provider = new NoCloudProvider();
#endif
            Status = _provider.IsAvailable ? (Enabled ? "Connecting..." : "Off") : "Not available in this build";
            if (_provider.IsAvailable && Enabled) _provider.SignIn(true, ok => { if (ok) Reconcile(false); else Status = "Not signed in"; });
        }

        /// <summary>Settings button: sign in (with UI) and sync now.</summary>
        public void TurnOn(Action<string> report)
        {
            if (!_provider.IsAvailable) { report?.Invoke("Cloud save needs Google Play Games (not set up in this build yet)."); return; }
            _provider.SignIn(false, ok =>
            {
                if (!ok) { Status = "Sign-in failed"; report?.Invoke("Google Play Games sign-in failed."); return; }
                _save.Data.Settings.CloudSave = true;
                _save.MarkDirty();
                Reconcile(true, report);
            });
        }

        public void TurnOff()
        {
            _save.Data.Settings.CloudSave = false;
            _save.MarkDirty();
            Status = "Off";
        }

        /// <summary>Upload a copy a few seconds from now (after a finished level).</summary>
        public void SyncSoon()
        {
            if (_provider.IsAvailable && Enabled && _provider.IsSignedIn) _uploadAt = Time.unscaledTime + 3f;
        }

        private void Update()
        {
            if (_uploadAt > 0f && Time.unscaledTime >= _uploadAt && !_busy) { _uploadAt = -1f; Upload(null); }
        }

        private void Upload(Action<string> report)
        {
            _busy = true;
            _save.SaveNow();
            _provider.Save(_save.ExportText(), ok =>
            {
                _busy = false;
                Status = ok ? "Saved " + DateTime.Now.ToString("HH:mm") : "Upload failed";
                report?.Invoke(ok ? "Progress saved to Google Play Games." : "Could not save to the cloud. Will try again later.");
            });
        }

        /// <summary>Downloads the cloud copy; keeps whichever profile has more progress.</summary>
        private void Reconcile(bool interactive, Action<string> report = null)
        {
            _busy = true;
            Status = "Syncing...";
            _provider.Load((ok, text) =>
            {
                _busy = false;
                if (ok && !string.IsNullOrEmpty(text) && _save.TryImport(text, out PlayerData cloud) && CloudSaveMerge.PreferCloud(_save.Data, cloud))
                {
                    Status = "Restored from cloud";
                    report?.Invoke("Found more progress in the cloud. Loading it...");
                    _game.LoadCloudProfile(cloud);
                    return;
                }
                Upload(interactive ? report : null);
            });
        }
    }
}
