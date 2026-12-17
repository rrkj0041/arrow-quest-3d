using System;
using ArrowQuest.Audio;
using ArrowQuest.Gameplay;
using ArrowQuest.Snake;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ArrowQuest.UI
{
    /// <summary>
    /// Warning screen before a special level (Hard, Super Hard, Extreme, Super Extreme, Boss):
    /// a coloured badge, what makes it harder, and the bigger reward. START plays it.
    /// </summary>
    public sealed class LevelIntroUI : UIScreen
    {
        private TextMeshProUGUI _title, _badge, _rules, _reward;
        private Image _badgeBg, _glow;
        private Action _onStart;
        private LevelTag _tag;

        public override bool IsPopup => true;

        protected override void Build()
        {
            RectTransform panel = PopupFrame.Build(Root, "CHALLENGE!", new Vector2(860f, 980f), () => UI.ClosePopup(this), out _title);
            PopTarget = panel;

            _glow = UIFactory.Image(panel, "Glow", Visuals.TextureFactory.Rays, new Color(1f, 1f, 1f, 0.35f));
            UIFactory.Place(_glow.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -300f), new Vector2(620f, 620f));
            _glow.raycastTarget = false;

            _badgeBg = UIFactory.Image(panel, "Badge", Visuals.TextureFactory.RoundedRect, Color.white, true);
            UIFactory.Place(_badgeBg.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -300f), new Vector2(640f, 170f));
            _badge = UIFactory.Heading(_badgeBg.rectTransform, "", 76f, Color.white);
            UIFactory.Stretch(_badge.rectTransform, 20, 20, 10, 10);

            _rules = UIFactory.Text(panel, "", UITheme.FontBody, Color.white, TextAlignmentOptions.Center, false);
            UIFactory.Place(_rules.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -500f), new Vector2(760f, 130f));
            _reward = UIFactory.Text(panel, "", UITheme.FontBody, UITheme.Gold, TextAlignmentOptions.Center, false);
            UIFactory.Place(_reward.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -640f), new Vector2(760f, 120f));

            UIButton start = UIFactory.Button(panel, "START", UITheme.Green, new Vector2(600f, 160f), () =>
            {
                UI.ClosePopup(this);
                _onStart?.Invoke();
            }, "play", 64f);
            UIFactory.Place(start.Rect, new Vector2(0.5f, 0f), new Vector2(0f, 130f), new Vector2(600f, 160f));
        }

        public void Present(int level, LevelTag tag, Action onStart)
        {
            _tag = tag;
            _onStart = onStart;
            _title.text = "LEVEL " + level;
            _badge.text = LevelTags.Name(tag).ToUpperInvariant();
            Color c = PuzzleManager.Hex(LevelTags.Color(tag));
            _badgeBg.color = tag == LevelTag.SuperExtreme ? new Color(0.08f, 0.08f, 0.1f) : c;
            _badge.color = tag == LevelTag.SuperExtreme ? c : Color.white;
            _glow.color = new Color(c.r, c.g, c.b, 0.45f);
            _rules.text = LevelTags.Rules(tag);
            _reward.text = "Reward: " + LevelTags.RewardText(tag);
        }

        protected override void OnShow()
        {
            Game.Audio.Play(_tag == LevelTag.SuperExtreme || _tag == LevelTag.Extreme ? Sfx.Blocked : Sfx.Unlock, 0.8f, 0.7f);
            Haptics.Medium();
        }

        protected override void Update()
        {
            base.Update();
            if (_glow != null) _glow.rectTransform.Rotate(0f, 0f, 20f * Time.unscaledDeltaTime);
            if (_badgeBg != null)
            {
                float s = 1f + Mathf.Sin(Time.unscaledTime * 5f) * 0.03f;
                _badgeBg.rectTransform.localScale = new Vector3(s, s, 1f);
            }
        }
    }
}
