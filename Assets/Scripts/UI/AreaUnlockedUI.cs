using ArrowQuest.Data;
using ArrowQuest.Progression;
using ArrowQuest.Visuals;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ArrowQuest.UI
{
    /// <summary>
    /// Celebration popup shown every 10 levels when a new 3D environment (area) opens:
    /// area name, biome and mood, a sky-coloured preview and the level range.
    /// </summary>
    public sealed class AreaUnlockedUI : UIScreen
    {
        private TextMeshProUGUI _name, _info, _levels;
        private UIGradient _preview;
        private UIButton _go;
        private int _area;

        public override bool IsPopup => true;

        protected override void Build()
        {
            RectTransform panel = PopupFrame.Build(Root, "NEW AREA!", new Vector2(860f, 1000f), Close, out _);
            PopTarget = panel;

            Image preview = UIFactory.Image(panel, "Preview", TextureFactory.RoundedRect, Color.white, true);
            UIFactory.Place(preview.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -330f), new Vector2(640f, 300f));
            _preview = preview.gameObject.AddComponent<UIGradient>();
            Image unlock = UIFactory.Image(preview.rectTransform, "Icon", TextureFactory.Icon("star"), Color.white);
            UIFactory.Place(unlock.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(150f, 150f));

            _name = UIFactory.Heading(panel, "", UITheme.FontLarge, UITheme.Heading);
            UIFactory.Place(_name.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -560f), new Vector2(780f, 90f));
            _info = UIFactory.Text(panel, "", UITheme.FontBody, UITheme.Text);
            UIFactory.Place(_info.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -640f), new Vector2(780f, 60f));
            _levels = UIFactory.Text(panel, "", UITheme.FontSmall, UITheme.Text);
            UIFactory.Place(_levels.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -700f), new Vector2(780f, 50f));

            _go = UIFactory.Button(panel, "EXPLORE", UITheme.Green, new Vector2(560f, 150f), Close, "play");
            UIFactory.Place(_go.Rect, new Vector2(0.5f, 0f), new Vector2(0f, 130f), new Vector2(560f, 150f));
        }

        /// <summary>Opens the popup for a 0-based area index.</summary>
        public void Present(int area)
        {
            _area = area;
            UI.OpenPopup(this);
        }

        protected override void OnShow()
        {
            WorldData t = Game.AreaTheme(_area);
            _name.text = t.Title;
            _info.text = t.Tagline;
            int first = LevelCatalog.FirstLevelOfArea(_area);
            int last = Mathf.Min(LevelCatalog.TotalLevels, first + LevelCatalog.LevelsPerStage - 1);
            _levels.text = $"Area {_area + 1} of {LevelCatalog.AreaCount}   •   Levels {first}-{last}";
            _preview.Set(t.SkyTop, Color.Lerp(t.SkyHorizon, t.Ground, 0.35f));
            Game.Audio.Play(ArrowQuest.Audio.Sfx.Unlock);
        }

        private void Close() => UI.ClosePopup(this);

        public override bool OnBack()
        {
            Close();
            return true;
        }
    }
}
