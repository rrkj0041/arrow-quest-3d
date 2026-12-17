using ArrowQuest.Economy;
using ArrowQuest.Progression;
using ArrowQuest.Visuals;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ArrowQuest.UI
{
    /// <summary>
    /// HUD over the 3D adventure map of a world: back, world name, star total, coins,
    /// three star chests and a Play button for the next level. Level nodes themselves are
    /// tapped in 3D (<see cref="Gameplay.WorldMapView"/>).
    /// </summary>
    public sealed class LevelSelectionUI : UIScreen
    {
        private TextMeshProUGUI _title;
        private TextMeshProUGUI _stars;
        private CoinCounter _coins;
        private UIButton _play;
        private readonly UIButton[] _chests = new UIButton[3];
        private UIButton _prev, _next;
        private TextMeshProUGUI _areaInfo;

        protected override void Build()
        {
            Image shade = UIFactory.Image(Root, "TopShade", null, Color.white);
            RectTransform ts = shade.rectTransform;
            ts.anchorMin = new Vector2(0f, 1f); ts.anchorMax = new Vector2(1f, 1f); ts.pivot = new Vector2(0.5f, 1f);
            ts.offsetMin = new Vector2(-200f, -460f); ts.offsetMax = new Vector2(200f, 200f);
            shade.gameObject.AddComponent<UIGradient>().Set(new Color(0.03f, 0.12f, 0.35f, 0.65f), new Color(0.03f, 0.12f, 0.35f, 0f));
            UIButton back = UIFactory.RoundButton(Root, "back", UITheme.Blue, 120f, () => Game.OpenWorldSelect());
            UIFactory.Place(back.Rect, new Vector2(0f, 1f), new Vector2(100f, -96f), new Vector2(120f, 120f));
            _coins = UIFactory.CoinPill(Root, new Vector2(1f, 1f), new Vector2(-36f, -48f));

            Image plate = UIFactory.Image(Root, "TitlePlate", TextureFactory.RoundedRect, UITheme.PanelDark, true);
            UIFactory.Place(plate.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -96f), new Vector2(600f, 130f));
            _title = UIFactory.Heading(plate.rectTransform, "", UITheme.FontLarge, Color.white);
            UIFactory.Stretch(_title.rectTransform, 20, 20, 6, 40);
            _stars = UIFactory.Text(plate.rectTransform, "", 30f, UITheme.Gold);
            UIFactory.Place(_stars.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 26f), new Vector2(580f, 40f));

            // Chest column on the left, on a dark plate so captions read on snow.
            Image chestPlate = UIFactory.Image(Root, "ChestPlate", TextureFactory.RoundedRect, UITheme.PanelDark, true);
            UIFactory.Place(chestPlate.rectTransform, new Vector2(0f, 1f), new Vector2(130f, -600f), new Vector2(210f, 640f));
            for (int i = 0; i < 3; i++)
            {
                int chest = i;
                UIButton b = UIFactory.RoundButton(Root, "chest", UITheme.Yellow, 120f, () => OnChest(chest), RewardManager.ChestStars[i] + " stars");
                UIFactory.Place(b.Rect, new Vector2(0f, 1f), new Vector2(130f, -390f - i * 200f), new Vector2(120f, 120f));
                _chests[i] = b;
            }

            // Area (environment) switcher: one area per 10 levels.
            Image areaPlate = UIFactory.Image(Root, "AreaPlate", TextureFactory.RoundedRect, UITheme.PanelDark, true);
            UIFactory.Place(areaPlate.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -205f), new Vector2(460f, 64f));
            _areaInfo = UIFactory.Text(areaPlate.rectTransform, "", UITheme.FontSmall, Color.white);
            UIFactory.Stretch(_areaInfo.rectTransform, 10, 10, 4, 4);
            _prev = UIFactory.RoundButton(Root, "left", UITheme.Blue, 110f, () => Game.OpenLevelSelect(Game.CurrentWorld, Game.CurrentStage - 1));
            UIFactory.Place(_prev.Rect, new Vector2(0.5f, 1f), new Vector2(-310f, -205f), new Vector2(110f, 110f));
            _next = UIFactory.RoundButton(Root, "right", UITheme.Blue, 110f, () => Game.OpenLevelSelect(Game.CurrentWorld, Game.CurrentStage + 1));
            UIFactory.Place(_next.Rect, new Vector2(0.5f, 1f), new Vector2(310f, -205f), new Vector2(110f, 110f));

            _play = UIFactory.Button(Root, "PLAY", UITheme.Green, new Vector2(560f, 160f), () => Game.StartLevel(TargetLevel()), "play", 64f);
            UIFactory.Place(_play.Rect, new Vector2(0.5f, 0f), new Vector2(0f, 140f), new Vector2(560f, 160f));

            TextMeshProUGUI tip = UIFactory.Text(Root, "Drag to scroll  •  Tap a level", UITheme.FontSmall, Color.white, TextAlignmentOptions.Center, false);
            tip.outlineWidth = 0.2f;
            tip.outlineColor = UITheme.Outline;
            UIFactory.Place(tip.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 260f), new Vector2(800f, 50f));
        }

        private int TargetLevel()
        {
            int world = Game.CurrentWorld;
            int first = LevelCatalog.FirstLevelOfStage(world, Game.CurrentStage), last = LevelCatalog.LastLevelOfStage(world, Game.CurrentStage);
            for (int n = first; n <= last; n++)
                if (Game.Progress.IsLevelUnlocked(n) && !Game.Progress.IsCompleted(n)) return n;
            // Everything here done: replay the lowest-star level.
            int best = first, bestStars = 4;
            for (int n = first; n <= last; n++)
            {
                int s = Game.Progress.GetStars(n);
                if (Game.Progress.IsLevelUnlocked(n) && s < bestStars) { best = n; bestStars = s; }
            }
            return best;
        }

        private void OnChest(int chest)
        {
            int world = Game.CurrentWorld;
            if (Game.ClaimChest(world, chest))
            {
                Vector2 from = RectTransformUtility.WorldToScreenPoint(null, _chests[chest].Rect.position);
                UI.FlyCoins(from, _coins, 8, null, () => _coins.SetTarget(Game.Currency.Balance));
                UI.Toast($"+{RewardManager.ChestCoins[chest]} coins!");
                RefreshChests();
            }
        }

        private void RefreshChests()
        {
            int world = Game.CurrentWorld;
            int stars = Game.Progress.StarsInWorld(world);
            for (int i = 0; i < 3; i++)
            {
                bool claimed = Game.Rewards.IsChestClaimed(world, i);
                bool ready = !claimed && stars >= RewardManager.ChestStars[i];
                _chests[i].Icon.color = claimed ? new Color(1f, 1f, 1f, 0.35f) : Color.white;
                _chests[i].SetBadge(ready ? "!" : null);
                if (_chests[i].Label != null) _chests[i].Label.text = claimed ? "Opened" : RewardManager.ChestStars[i] + " stars";
            }
        }

        protected override void OnShow()
        {
            int world = Game.CurrentWorld;
            _coins.SetImmediate(Game.Currency.Balance);
            int stage = Game.CurrentStage;
            _title.text = Game.AreaTheme(Game.CurrentArea).Title.ToUpperInvariant();
            _stars.text = $"{Game.Worlds[world].Title}  •  {Game.Progress.StarsInWorld(world)} / {LevelCatalog.LevelsInWorld(world) * 3} stars";
            int stages = LevelCatalog.StagesInWorld(world);
            _areaInfo.text = $"Area {stage + 1}/{stages}  •  Levels {LevelCatalog.FirstLevelOfStage(world, stage)}-{LevelCatalog.LastLevelOfStage(world, stage)}";
            _prev.gameObject.SetActive(stage > 0);
            bool nextExists = stage + 1 < stages;
            _next.gameObject.SetActive(nextExists);
            if (nextExists) _next.Icon.color = Game.Progress.IsStageUnlocked(world, stage + 1) ? Color.white : new Color(1f, 1f, 1f, 0.4f);
            int target = TargetLevel();
            _play.SetText(Game.Progress.IsCompleted(target) ? "REPLAY " + target : "PLAY " + target);
            RefreshChests();
        }

        public override bool OnBack()
        {
            Game.OpenWorldSelect();
            return true;
        }
    }
}
