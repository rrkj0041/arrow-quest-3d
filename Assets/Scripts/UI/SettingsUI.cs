using TMPro;
using UnityEngine;

namespace ArrowQuest.UI
{
    /// <summary>Settings popup: music, sound, vibration, reset progress (two-step confirm) and version.</summary>
    public sealed class SettingsUI : UIScreen
    {
        private UISwitch _music, _sound, _vibration;
        private UIButton _reset;
        private bool _confirmReset;

        public override bool IsPopup => true;

        protected override void Build()
        {
            RectTransform panel = PopupFrame.Build(Root, "SETTINGS", new Vector2(840f, 1080f), () => UI.ClosePopup(this), out _);
            PopTarget = panel;

            _music = UIFactory.Switch(panel, "music", "Music", true, on => Game.SetMusic(on));
            UIFactory.Place((RectTransform)_music.transform, new Vector2(0.5f, 1f), new Vector2(0f, -200f), new Vector2(720f, 120f));
            _sound = UIFactory.Switch(panel, "sound", "Sound effects", true, on => Game.SetSound(on));
            UIFactory.Place((RectTransform)_sound.transform, new Vector2(0.5f, 1f), new Vector2(0f, -340f), new Vector2(720f, 120f));
            _vibration = UIFactory.Switch(panel, "vibration", "Vibration", true, on => Game.SetVibration(on));
            UIFactory.Place((RectTransform)_vibration.transform, new Vector2(0.5f, 1f), new Vector2(0f, -480f), new Vector2(720f, 120f));

            UIButton tutorial = UIFactory.Button(panel, "HOW TO PLAY", UITheme.Cyan, new Vector2(620f, 120f), () =>
            {
                UI.ClosePopup(this);
                UI.Toast("Tap an arrow: it slides out if nothing is in its way.", 3f);
            }, "hint", UITheme.FontBody);
            UIFactory.Place(tutorial.Rect, new Vector2(0.5f, 1f), new Vector2(0f, -640f), new Vector2(620f, 120f));

            _reset = UIFactory.Button(panel, "RESET PROGRESS", UITheme.Red, new Vector2(620f, 120f), OnReset, "restart", UITheme.FontBody);
            UIFactory.Place(_reset.Rect, new Vector2(0.5f, 1f), new Vector2(0f, -790f), new Vector2(620f, 120f));

            TextMeshProUGUI version = UIFactory.Text(panel, "Arrow Quest 3D  v" + Application.version, UITheme.FontSmall, UITheme.TextSoft, TextAlignmentOptions.Center, false);
            UIFactory.Place(version.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 70f), new Vector2(700f, 50f));
        }

        private void OnReset()
        {
            if (!_confirmReset)
            {
                _confirmReset = true;
                _reset.SetText("TAP AGAIN TO CONFIRM");
                return;
            }
            Game.ResetProgress();
        }

        protected override void OnShow()
        {
            _confirmReset = false;
            _reset.SetText("RESET PROGRESS");
            _music.Set(Game.Data.Settings.MusicOn, false);
            _sound.Set(Game.Data.Settings.SoundOn, false);
            _vibration.Set(Game.Data.Settings.VibrationOn, false);
        }
    }
}
