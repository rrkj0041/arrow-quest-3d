using UnityEngine;

namespace ArrowQuest.UI
{
    /// <summary>Pause popup: resume, restart, back to map/home, music and sound switches.</summary>
    public sealed class PauseUI : UIScreen
    {
        private UISwitch _music, _sound;

        public override bool IsPopup => true;

        protected override void Build()
        {
            RectTransform panel = PopupFrame.Build(Root, "PAUSED", new Vector2(820f, 1060f), () => Game.Resume(), out _);
            PopTarget = panel;

            UIButton resume = UIFactory.Button(panel, "RESUME", UITheme.Green, new Vector2(620f, 150f), () => Game.Resume(), "play");
            UIFactory.Place(resume.Rect, new Vector2(0.5f, 1f), new Vector2(0f, -190f), new Vector2(620f, 150f));
            UIButton restart = UIFactory.Button(panel, "RESTART", UITheme.Purple, new Vector2(620f, 140f), () =>
            {
                Game.Resume();
                Game.Restart();
            }, "restart");
            UIFactory.Place(restart.Rect, new Vector2(0.5f, 1f), new Vector2(0f, -360f), new Vector2(620f, 140f));
            UIButton map = UIFactory.Button(panel, "MAP", UITheme.Blue, new Vector2(300f, 130f), () => Game.QuitToMap(), "map", UITheme.FontBody);
            UIFactory.Place(map.Rect, new Vector2(0.5f, 1f), new Vector2(-160f, -520f), new Vector2(300f, 130f));
            UIButton home = UIFactory.Button(panel, "HOME", UITheme.Orange, new Vector2(300f, 130f), () => Game.OpenMainMenu(), "home", UITheme.FontBody);
            UIFactory.Place(home.Rect, new Vector2(0.5f, 1f), new Vector2(160f, -520f), new Vector2(300f, 130f));

            _music = UIFactory.Switch(panel, "music", "Music", true, on => Game.SetMusic(on));
            UIFactory.Place((RectTransform)_music.transform, new Vector2(0.5f, 1f), new Vector2(0f, -700f), new Vector2(700f, 120f));
            _sound = UIFactory.Switch(panel, "sound", "Sound", true, on => Game.SetSound(on));
            UIFactory.Place((RectTransform)_sound.transform, new Vector2(0.5f, 1f), new Vector2(0f, -840f), new Vector2(700f, 120f));
        }

        protected override void OnShow()
        {
            _music.Set(Game.Data.Settings.MusicOn, false);
            _sound.Set(Game.Data.Settings.SoundOn, false);
        }

        public override bool OnBack()
        {
            Game.Resume();
            return true;
        }
    }
}
