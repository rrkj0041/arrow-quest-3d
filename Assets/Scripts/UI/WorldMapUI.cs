using ArrowQuest.Data;
using ArrowQuest.Progression;
using ArrowQuest.Visuals;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ArrowQuest.UI
{
    /// <summary>World selection: one card per world with lock state, completion % and stars.</summary>
    public sealed class WorldMapUI : UIScreen
    {
        private sealed class Card
        {
            public UIButton Button;
            public TextMeshProUGUI Title, Info, Percent;
            public Image Lock, Fill;
        }

        private readonly Card[] _cards = new Card[LevelCatalog.WorldCount];
        private CoinCounter _coins;

        protected override void Build()
        {
            UIFactory.Background(Root, UITheme.BgTop, UITheme.BgBottom);
            UIButton back = UIFactory.RoundButton(Root, "back", UITheme.Blue, 120f, () => Game.OpenMainMenu());
            UIFactory.Place(back.Rect, new Vector2(0f, 1f), new Vector2(100f, -96f), new Vector2(120f, 120f));
            _coins = UIFactory.CoinPill(Root, new Vector2(1f, 1f), new Vector2(-36f, -48f));
            TextMeshProUGUI head = UIFactory.Heading(Root, "WORLDS", UITheme.FontTitle, UITheme.Heading);
            UIFactory.Place(head.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -96f), new Vector2(560f, 110f));

            // Ten biome cards in a 2 x 5 grid.
            const float cw = 480f, ch = 290f;
            for (int i = 0; i < LevelCatalog.WorldCount; i++)
            {
                int world = i;
                var c = new Card();
                float x = (i % 2 == 0 ? -1f : 1f) * (cw * 0.5f + 12f);
                float y = -320f - (i / 2) * (ch + 26f);
                c.Button = UIFactory.Button(Root, "", Color.white, new Vector2(cw, ch), () => Game.OpenLevelSelect(world));
                UIFactory.Place(c.Button.Rect, new Vector2(0.5f, 1f), new Vector2(x, y), new Vector2(cw, ch));

                Image icon = UIFactory.Image(c.Button.Rect, "Badge", TextureFactory.Circle, new Color(1f, 1f, 1f, 0.25f));
                UIFactory.Place(icon.rectTransform, new Vector2(0f, 1f), new Vector2(72f, -70f), new Vector2(100f, 100f));
                TextMeshProUGUI number = UIFactory.Heading(icon.rectTransform, (i + 1).ToString(), 56f, Color.white);
                UIFactory.Stretch(number.rectTransform);

                c.Title = UIFactory.Heading(c.Button.Rect, "", UITheme.FontBody, Color.white);
                c.Title.alignment = TextAlignmentOptions.Left;
                c.Title.enableAutoSizing = true; c.Title.fontSizeMin = 26f; c.Title.fontSizeMax = UITheme.FontBody;
                UIFactory.Place(c.Title.rectTransform, new Vector2(0f, 1f), new Vector2(136f, -70f), new Vector2(320f, 70f), new Vector2(0f, 0.5f));
                c.Info = UIFactory.Text(c.Button.Rect, "", 28f, Color.white, TextAlignmentOptions.Left, false);
                UIFactory.Place(c.Info.rectTransform, new Vector2(0f, 1f), new Vector2(30f, -158f), new Vector2(420f, 80f), new Vector2(0f, 0.5f));

                RectTransform bar = UIFactory.Rect("Bar", c.Button.Rect);
                UIFactory.Place(bar, new Vector2(0f, 0f), new Vector2(30f, 48f), new Vector2(300f, 28f), new Vector2(0f, 0.5f));
                Image bg = UIFactory.Image(bar, "Bg", TextureFactory.RoundedRect, new Color(0f, 0f, 0f, 0.3f), true);
                UIFactory.Stretch(bg.rectTransform);
                c.Fill = UIFactory.Image(bar, "Fill", TextureFactory.RoundedRect, UITheme.Yellow, true);
                RectTransform f = c.Fill.rectTransform;
                f.anchorMin = Vector2.zero; f.anchorMax = new Vector2(0f, 1f); f.pivot = new Vector2(0f, 0.5f);
                f.offsetMin = new Vector2(4f, 4f); f.offsetMax = new Vector2(4f, -4f);
                c.Percent = UIFactory.Text(c.Button.Rect, "0%", UITheme.FontSmall, Color.white);
                UIFactory.Place(c.Percent.rectTransform, new Vector2(1f, 0f), new Vector2(-70f, 48f), new Vector2(120f, 50f));

                c.Lock = UIFactory.Image(c.Button.Rect, "Lock", TextureFactory.Icon("lock"), Color.white);
                UIFactory.Place(c.Lock.rectTransform, new Vector2(1f, 0f), new Vector2(-70f, 60f), new Vector2(80f, 80f));
                _cards[i] = c;
            }
        }
        protected override void OnShow()
        {
            _coins.SetImmediate(Game.Currency.Balance);
            for (int i = 0; i < _cards.Length; i++)
            {
                Card c = _cards[i];
                WorldData w = Game.Worlds[i];
                bool unlocked = Game.Progress.IsWorldUnlocked(i);
                Color accent = w.UiAccent;
                c.Button.GetComponent<UIGradient>().Set(UITheme.Lighten(accent, 0.25f), UITheme.Darken(accent, unlocked ? 0.8f : 0.45f));
                c.Button.Background.SetVerticesDirty();
                c.Title.text = w.Title;
                c.Title.outlineColor = UITheme.Darken(accent, 0.4f);
                int done = Game.Progress.CompletedInWorld(i);
                int stars = Game.Progress.StarsInWorld(i);
                int first = LevelCatalog.FirstLevelOfWorld(i), last = LevelCatalog.LastLevelOfWorld(i);
                c.Info.text = unlocked
                    ? $"Levels {first}-{last}\n{stars}/{LevelCatalog.LevelsInWorld(i) * 3} stars  •  10 areas"
                    : (i > 0 ? $"Levels {first}-{last}\nFinish {Game.Worlds[i - 1].Title}" : "Locked");
                float pct = Game.Progress.WorldCompletion(i);
                c.Fill.rectTransform.sizeDelta = new Vector2(Mathf.Max(20f, 292f * pct), c.Fill.rectTransform.sizeDelta.y);
                c.Percent.text = Mathf.RoundToInt(pct * 100f) + "%";
                c.Percent.gameObject.SetActive(unlocked);
                c.Fill.transform.parent.gameObject.SetActive(unlocked);
                c.Lock.gameObject.SetActive(!unlocked);
                _ = done;
            }
        }

        public override bool OnBack()
        {
            Game.OpenMainMenu();
            return true;
        }
    }
}
