using System.Collections;
using System.Collections.Generic;
using ArrowQuest.Data;
using UnityEngine;

namespace ArrowQuest.Audio
{
    public enum Sfx
    {
        Click,
        Select,
        Slide,
        Exit,
        Blocked,
        Unlock,
        Coin,
        Star,
        Undo,
        Victory,
        Fail
    }

    /// <summary>
    /// Plays music and pooled one-shot sound effects, honouring the player's settings.
    /// Clips are synthesized once by <see cref="ProceduralAudio"/>.
    /// </summary>
    public sealed class AudioManager : MonoBehaviour
    {
        private readonly Dictionary<Sfx, AudioClip> _clips = new Dictionary<Sfx, AudioClip>();
        private readonly Dictionary<Sfx, float> _lastPlayed = new Dictionary<Sfx, float>();
        private AudioSource[] _voices;
        private int _nextVoice;
        private AudioSource _music;
        private SoundSettings _settings;
        private GameSettingsData _player;
        private Coroutine _musicFade;

        public bool IsReady { get; private set; }

        public void Initialize(SoundSettings settings, GameSettingsData playerSettings)
        {
            _settings = settings;
            _player = playerSettings;
            _voices = new AudioSource[Mathf.Max(2, settings.Voices)];
            for (int i = 0; i < _voices.Length; i++)
            {
                _voices[i] = gameObject.AddComponent<AudioSource>();
                _voices[i].playOnAwake = false;
                _voices[i].spatialBlend = 0f;
            }
            _music = gameObject.AddComponent<AudioSource>();
            _music.playOnAwake = false;
            _music.loop = true;
            _music.spatialBlend = 0f;
            _music.priority = 0;
        }

        /// <summary>Synthesizes clips over a few frames so the splash animation stays smooth.</summary>
        public IEnumerator GenerateClips()
        {
            _clips[Sfx.Click] = ProceduralAudio.Click();
            _clips[Sfx.Select] = ProceduralAudio.Select();
            _clips[Sfx.Slide] = ProceduralAudio.Slide();
            yield return null;
            _clips[Sfx.Exit] = ProceduralAudio.Exit();
            _clips[Sfx.Blocked] = ProceduralAudio.Blocked();
            _clips[Sfx.Fail] = ProceduralAudio.Fail();
            yield return null;
            _clips[Sfx.Unlock] = ProceduralAudio.Unlock();
            _clips[Sfx.Coin] = ProceduralAudio.Coin();
            _clips[Sfx.Star] = ProceduralAudio.Star();
            _clips[Sfx.Undo] = ProceduralAudio.Undo();
            yield return null;
            _clips[Sfx.Victory] = ProceduralAudio.Victory();
            yield return null;
            // Recorded CC0 sounds (Resources/Audio) replace the synthesized ones; Victory and Music stay synthesized.
            foreach (Sfx sfx in new[] { Sfx.Click, Sfx.Select, Sfx.Slide, Sfx.Exit, Sfx.Blocked, Sfx.Fail, Sfx.Unlock, Sfx.Coin, Sfx.Star, Sfx.Undo, Sfx.Victory })
            {
                AudioClip rec = Resources.Load<AudioClip>("Audio/" + sfx.ToString().ToLowerInvariant());
                if (rec != null) _clips[sfx] = rec;
            }
            AudioClip recMusic = Resources.Load<AudioClip>("Audio/music");
            _music.clip = recMusic != null ? recMusic : ProceduralAudio.Music();
            IsReady = true;
            ApplySettings();
        }

        public void Play(Sfx sfx, float volumeScale = 1f, float pitch = 1f)
        {
            if (!IsReady || _player == null || !_player.SoundOn) return;
            if (!_clips.TryGetValue(sfx, out AudioClip clip) || clip == null) return;
            float now = Time.unscaledTime;
            if (_lastPlayed.TryGetValue(sfx, out float last) && now - last < _settings.MinRetriggerSeconds) return;
            _lastPlayed[sfx] = now;

            AudioSource src = _voices[_nextVoice];
            _nextVoice = (_nextVoice + 1) % _voices.Length;
            src.pitch = pitch * (1f + Random.Range(-_settings.PitchVariation, _settings.PitchVariation));
            src.volume = Mathf.Clamp01(_settings.MasterSfxVolume * _player.SfxVolume * volumeScale);
            src.clip = clip;
            src.Play();
        }

        /// <summary>Call after the player changes sound/music settings.</summary>
        public void ApplySettings()
        {
            if (_music == null || _player == null) return;
            float target = _settings.MasterMusicVolume * _player.MusicVolume;
            if (_player.MusicOn && _music.clip != null)
            {
                if (!_music.isPlaying)
                {
                    _music.volume = 0f;
                    _music.Play();
                }
                FadeMusic(target);
            }
            else
            {
                FadeMusic(0f, stopAtEnd: true);
            }
        }

        private void FadeMusic(float to, bool stopAtEnd = false)
        {
            if (_musicFade != null) StopCoroutine(_musicFade);
            _musicFade = StartCoroutine(FadeRoutine(to, stopAtEnd));
        }

        private IEnumerator FadeRoutine(float to, bool stop)
        {
            float from = _music.volume;
            float t = 0f;
            while (t < 0.6f)
            {
                t += Time.unscaledDeltaTime;
                _music.volume = Mathf.Lerp(from, to, t / 0.6f);
                yield return null;
            }
            _music.volume = to;
            if (stop) _music.Stop();
            _musicFade = null;
        }

        /// <summary>Ducks music (e.g. while a test ad overlay is visible).</summary>
        public void SetMusicPaused(bool paused)
        {
            if (_music == null) return;
            if (paused) _music.Pause();
            else if (_player != null && _player.MusicOn) _music.UnPause();
        }
    }
}
