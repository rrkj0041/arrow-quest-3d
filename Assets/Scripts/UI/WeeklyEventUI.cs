using ArrowQuest.Progression;
using ArrowQuest.Snake;
using ArrowQuest.Visuals;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ArrowQuest.UI
{
    /// <summary>This week's event: 5 themed levels in order, rewards, and days left.</summary>
    public sealed class WeeklyEventUI : UIScreen
    {
        private TextMeshProUGUI _theme, _info;
        private readonly Image[] _nodes = new Image[WeeklyEventManager.LevelsPerWeek];
        private readonly TextMeshProUGUI[] _labels = new TextMeshProUGUI[WeeklyEventManager.LevelsPerWeek];
        private UIButton _play;

        public override bool IsPopup => true;

        protected override void Build()
        {
            RectTransform panel = PopupFrame.Build(Root, "WEEKLY EVENT", new Vector2(880f, 1120f), () => UI.ClosePopup(this), out _);
            PopTarget = panel;
            _theme = UIFactory.Heading(panel, "", UITheme.FontLarge, UITheme.Heading);
            UIFactory.Place(_theme.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -190f), new Vector2(800f, 90f));
            _info = UIFactory.Text(panel, "", UITheme.FontSmall, UITheme.TextSoft, TextAlignmentOptions.Center, false);
            UIFactory.Place(_info.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -290f), new Vector2(780f, 110f));

            for (int i = 0; i < _nodes.Length; i++)
            {
                float x = -320f + i * 160f;
                Image node = UIFactory.Image(panel, "Node" + i, TextureFactory.Icon(i == _nodes.Length - 1 ? "trophy" : "star"), Color.white);
                UIFactory.Place(node.rectTransform, new Vector2(0.5f, 1f), new Vector2(x, -470f), new Vector2(120f, 120f));
                _nodes[i] = node;
                TextMeshProUGUI l = UIFactory.Text(panel, (i + 1).ToString(), UITheme.FontSmall, Color.white);
                UIFactory.Place(l.rectTransform, new Vector2(0.5f, 1f), new Vector2(x, -570f), new Vector2(150f, 50f));
                _labels[i] = l;
            }

            TextMeshProUGUI rewards = UIFactory.Text(panel,
                $"Each level: +{WeeklyEventManager.CoinsPerLevel} coins\nAll 5 levels: +{WeeklyEventManager.FinalGems} gems and a step towards Weekly Champion",
                UITheme.FontSmall, UITheme.Gold, TextAlignmentOptions.Center, false);
            UIFactory.Place(rewards.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -700f), new Vector2(780f, 130f));

            _play = UIFactory.Button(panel, "PLAY", UITheme.Green, new Vector2(600f, 150f), () => Game.StartWeekly(), "play", 60f);
            UIFactory.Place(_play.Rect, new Vector2(0.5f, 0f), new Vector2(0f, 120f), new Vector2(600f, 150f));
        }

        protected override void OnShow()
        {
            int week = Game.Weekly.WeekIndex;
            int cleared = Game.Weekly.Cleared;
            int area = ((week * 7) % LevelCatalog.AreaCount + LevelCatalog.AreaCount) % LevelCatalog.AreaCount;
            _theme.text = Game.AreaTheme(area).Title + " Week";
            _info.text = $"Ends in {Game.Weekly.DaysLeft} day(s).  {cleared}/{WeeklyEventManager.LevelsPerWeek} cleared.\nLevels 1-4 are Hard, level 5 is the Boss.";
            for (int i = 0; i < _nodes.Length; i++)
            {
                bool done = i < cleared, next = i == cleared;
                _nodes[i].color = done ? UITheme.Gold : next ? Color.white : new Color(1f, 1f, 1f, 0.3f);
                _nodes[i].rectTransform.localScale = Vector3.one * (next ? 1.15f : 1f);
                _labels[i].text = i == _nodes.Length - 1 ? "Boss" : LevelTags.Name(WeeklyEventManager.BoardTag(i));
            }
            bool all = cleared >= WeeklyEventManager.LevelsPerWeek;
            _play.SetText(all ? "ALL DONE!" : "PLAY LEVEL " + (cleared + 1));
            _play.SetInteractable(!all);
        }

        protected override void Update()
        {
            base.Update();
            if (!IsVisible || _nodes[0] == null) return;
            int next = Game.Weekly.Cleared;
            if (next < _nodes.Length)
            {
                float s = 1.15f + Mathf.Sin(Time.unscaledTime * 4f) * 0.06f;
                _nodes[next].rectTransform.localScale = new Vector3(s, s, 1f);
            }
        }
    }
}
