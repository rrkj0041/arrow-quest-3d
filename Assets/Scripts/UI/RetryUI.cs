using ArrowQuest.Economy;
using ArrowQuest.Visuals;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ArrowQuest.UI
{
    /// <summary>Out of hearts: buy one more heart (coins or gems) and continue, retry, or go to the map.</summary>
    public sealed class RetryUI : UIScreen
    {
        private TextMeshProUGUI _info;
        private UIButton _coinHeart, _gemHeart;

        protected override void Build()
        {
            Image dim = UIFactory.Image(Root, "Dim", null, UITheme.Dim);
            UIFactory.Stretch(dim.rectTransform, -400, -400, -400, -400);
            dim.raycastTarget = true;

            if (SampleLook.Simple) { BuildSimple(); return; }

            RectTransform panel = UIFactory.Panel(Root, new Vector2(860f, 1120f), UITheme.PanelTop, UITheme.PanelBottom);
            UIFactory.Place(panel, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(860f, 1120f));
            PopTarget = panel;

            Image icon = UIFactory.Image(panel, "Icon", TextureFactory.Icon("heart"), UITheme.Red);
            UIFactory.Place(icon.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -130f), new Vector2(160f, 160f));
            TextMeshProUGUI head = UIFactory.Heading(panel, "OUT OF HEARTS", UITheme.FontTitle, UITheme.Heading);
            UIFactory.Place(head.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -290f), new Vector2(780f, 110f));
            _info = UIFactory.Text(panel, "", UITheme.FontBody, Color.white, TextAlignmentOptions.Center, false);
            UIFactory.Place(_info.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -400f), new Vector2(740f, 100f));

            _coinHeart = UIFactory.Button(panel, $"+1 HEART  {ShopManager.HeartCoinPrice} coins", UITheme.Orange, new Vector2(680f, 130f), () => Game.Revive(false), "heart", 42f);
            UIFactory.Place(_coinHeart.Rect, new Vector2(0.5f, 0f), new Vector2(0f, 560f), new Vector2(680f, 130f));
            _gemHeart = UIFactory.Button(panel, $"+1 HEART  {ShopManager.HeartGemPrice} gems", UITheme.Cyan, new Vector2(680f, 130f), () => Game.Revive(true), "gem", 42f);
            UIFactory.Place(_gemHeart.Rect, new Vector2(0.5f, 0f), new Vector2(0f, 410f), new Vector2(680f, 130f));
            UIButton retry = UIFactory.Button(panel, "TRY AGAIN", UITheme.Green, new Vector2(680f, 130f), () => Game.RetryLevel(), "restart", 48f);
            UIFactory.Place(retry.Rect, new Vector2(0.5f, 0f), new Vector2(0f, 250f), new Vector2(680f, 130f));
            UIButton map = UIFactory.Button(panel, "MAP", UITheme.Blue, new Vector2(680f, 110f), () => Game.QuitToMap(), "map", UITheme.FontBody);
            UIFactory.Place(map.Rect, new Vector2(0.5f, 0f), new Vector2(0f, 100f), new Vector2(680f, 110f));
        }

        private UIButton _adLife;

        /// <summary>"Out of lives": Continue with full lives for coins, or Restart (video button only when the ad switch is on).</summary>
        private void BuildSimple()
        {
            RectTransform panel = UIFactory.Panel(Root, new Vector2(820f, 900f), UITheme.PanelTop, UITheme.PanelBottom);
            UIFactory.Place(panel, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(820f, 900f));
            PopTarget = panel;

            TextMeshProUGUI head = UIFactory.Heading(panel, "OUT OF LIVES", UITheme.FontTitle, UITheme.Heading);
            UIFactory.Place(head.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -100f), new Vector2(760f, 110f));
            Image icon = UIFactory.Image(panel, "Icon", TextureFactory.Icon("heart"), UITheme.Red);
            UIFactory.Place(icon.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -250f), new Vector2(150f, 150f));
            _info = UIFactory.Text(panel, "", UITheme.FontBody, Color.white, TextAlignmentOptions.Center, false);
            UIFactory.Place(_info.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -390f), new Vector2(720f, 90f));

            _coinHeart = UIFactory.Button(panel, $"CONTINUE  {ShopManager.FullLivesPrice} coins", UITheme.Green, new Vector2(660f, 130f), () => Game.ReviveFullWithCoins(), "heart", 42f);
            UIFactory.Place(_coinHeart.Rect, new Vector2(0.5f, 0f), new Vector2(0f, 400f), new Vector2(660f, 130f));
            _adLife = UIFactory.Button(panel, "+1 LIFE  (video)", UITheme.Blue, new Vector2(660f, 130f), () => Game.ReviveWithAd(), "heart", 42f);
            UIFactory.Place(_adLife.Rect, new Vector2(0.5f, 0f), new Vector2(0f, 250f), new Vector2(660f, 130f));
            UIButton retry = UIFactory.Button(panel, "RESTART", UITheme.Red, new Vector2(660f, 130f), () => Game.RetryLevel(), "restart", 48f);
            UIFactory.Place(retry.Rect, new Vector2(0.5f, 0f), new Vector2(0f, 100f), new Vector2(660f, 130f));
        }

        protected override void OnShow()
        {
            var b = Game.Puzzle.Board;
            int left = b != null ? b.Remaining : 0;
            if (SampleLook.Simple)
            {
                _info.text = left == 1 ? "Only 1 arrow left. So close!" : $"{left} arrows left. Continue with full lives!";
                _coinHeart.SetInteractable(Game.Currency.CanAfford(ShopManager.FullLivesPrice));
                _adLife.gameObject.SetActive(Game.Ads.RewardedButtonsVisible);
                return;
            }
            _info.text = left == 1 ? "Only 1 arrow left. So close!" : $"{left} arrows left. Buy a heart to keep going!";
            _coinHeart.SetInteractable(Game.Currency.CanAfford(ShopManager.HeartCoinPrice));
            _gemHeart.SetInteractable(Game.Shop.Gems >= ShopManager.HeartGemPrice);
        }

        public override bool OnBack()
        {
            Game.QuitToMap();
            return true;
        }
    }
}
