using TMPro;
using UnityEngine;

namespace ArrowQuest.UI
{
    /// <summary>Settings popup: music, sound, vibration, reset progress (two-step confirm) and version.</summary>
    public sealed class SettingsUI : UIScreen
    {
        private UISwitch _music, _sound, _vibration, _colorblind, _idle;
        private UIButton _cloud;
        private TMPro.TextMeshProUGUI _cloudStatus;
        private UIButton _reset;
        private bool _confirmReset;

        public override bool IsPopup => true;

        protected override void Build()
        {
            RectTransform panel = PopupFrame.Build(Root, "SETTINGS", new Vector2(840f, 1500f), () => UI.ClosePopup(this), out _);
            PopTarget = panel;

            _music = UIFactory.Switch(panel, "music", "Music", true, on => Game.SetMusic(on));
            UIFactory.Place((RectTransform)_music.transform, new Vector2(0.5f, 1f), new Vector2(0f, -200f), new Vector2(720f, 120f));
            _sound = UIFactory.Switch(panel, "sound", "Sound effects", true, on => Game.SetSound(on));
            UIFactory.Place((RectTransform)_sound.transform, new Vector2(0.5f, 1f), new Vector2(0f, -340f), new Vector2(720f, 120f));
            _vibration = UIFactory.Switch(panel, "vibration", "Vibration", true, on => Game.SetVibration(on));
            UIFactory.Place((RectTransform)_vibration.transform, new Vector2(0.5f, 1f), new Vector2(0f, -480f), new Vector2(720f, 120f));

            _colorblind = UIFactory.Switch(panel, "hint", "Colourblind mode", false, on => Game.SetColorblind(on));
            UIFactory.Place((RectTransform)_colorblind.transform, new Vector2(0.5f, 1f), new Vector2(0f, -620f), new Vector2(720f, 120f));
            _idle = UIFactory.Switch(panel, "pointer", "Hints when stuck", true, on => Game.SetIdleHints(on));
            UIFactory.Place((RectTransform)_idle.transform, new Vector2(0.5f, 1f), new Vector2(0f, -760f), new Vector2(720f, 120f));

            _cloud = UIFactory.Button(panel, "CLOUD SAVE", UITheme.Green, new Vector2(620f, 110f), OnCloud, "globe", UITheme.FontBody);
            UIFactory.Place(_cloud.Rect, new Vector2(0.5f, 1f), new Vector2(0f, -900f), new Vector2(620f, 110f));
            _cloudStatus = UIFactory.Text(panel, "", 28f, UITheme.TextSoft);
            UIFactory.Place(_cloudStatus.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -980f), new Vector2(700f, 44f));

            UIButton tutorial = UIFactory.Button(panel, "HOW TO PLAY", UITheme.Cyan, new Vector2(620f, 110f), () =>
            {
                UI.ClosePopup(this);
                UI.Toast("Tap an arrow: it slides out if nothing is in its way. Hold an arrow to see its path.", 3.5f);
            }, "hint", UITheme.FontBody);
            UIFactory.Place(tutorial.Rect, new Vector2(0.5f, 1f), new Vector2(0f, -1080f), new Vector2(620f, 110f));

            _reset = UIFactory.Button(panel, "RESET PROGRESS", UITheme.Red, new Vector2(620f, 110f), OnReset, "restart", UITheme.FontBody);
            UIFactory.Place(_reset.Rect, new Vector2(0.5f, 1f), new Vector2(0f, -1220f), new Vector2(620f, 110f));

            TextMeshProUGUI version = UIFactory.Text(panel, "Slinqo 3D  v" + Application.version, UITheme.FontSmall, UITheme.TextSoft, TextAlignmentOptions.Center, false);
            UIFactory.Place(version.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 70f), new Vector2(700f, 50f));
        }

        private void OnCloud()
        {
            if (Game.Cloud.Enabled && Game.Cloud.IsSignedIn)
            {
                Game.Cloud.TurnOff();
                RefreshCloud();
                return;
            }
            _cloudStatus.text = "Connecting...";
            Game.Cloud.TurnOn(msg => { UI.Toast(msg, 2.5f); RefreshCloud(); });
        }

        private void RefreshCloud()
        {
            bool on = Game.Cloud.Enabled && Game.Cloud.IsSignedIn;
            _cloud.SetText(on ? "CLOUD SAVE: ON" : "CLOUD SAVE: OFF");
            _cloudStatus.text = Game.Cloud.IsAvailable ? "Google Play Games  •  " + Game.Cloud.Status : "Google Play Games: coming soon";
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
            _colorblind.Set(Game.Data.Settings.ColorblindMode, false);
            _idle.Set(Game.Data.Settings.IdleHints, false);
            RefreshCloud();
        }
    }
}
