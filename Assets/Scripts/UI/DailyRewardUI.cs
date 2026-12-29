using ArrowQuest.Visuals;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ArrowQuest.UI
{
    /// <summary>Daily login reward popup: 7-day streak calendar and a claim button (once per day).</summary>
    public sealed class DailyRewardUI : UIScreen
    {
        private const int Days = 7;
        private readonly Image[] _tiles = new Image[Days];
        private readonly TextMeshProUGUI[] _amounts = new TextMeshProUGUI[Days];
        private readonly Image[] _checks = new Image[Days];
        private UIButton _claim;
        private CoinCounter _coins;
        private TextMeshProUGUI _info;

        public override bool IsPopup => true;

        protected override void Build()
        {
            RectTransform panel = PopupFrame.Build(Root, "DAILY REWARD", new Vector2(900f, 1220f), () => UI.ClosePopup(this), out _);
            PopTarget = panel;
            _coins = UIFactory.CoinPill(panel, new Vector2(0.5f, 1f), new Vector2(0f, -120f));
            _coins.GetComponent<RectTransform>().pivot = new Vector2(0.5f, 1f);

            int[] rewards = Game.Config.Economy.DailyRewards;
            for (int i = 0; i < Days; i++)
            {
                bool big = i == Days - 1;
                int col = big ? 0 : i % 3, row = big ? 2 : i / 3;
                Vector2 size = big ? new Vector2(760f, 160f) : new Vector2(240f, 210f);
                Vector2 pos = big ? new Vector2(0f, -810f) : new Vector2((col - 1) * 260f, -360f - row * 230f);
                Image tile = UIFactory.Image(panel, "Day" + (i + 1), TextureFactory.RoundedRect, Color.white, true);
                UIFactory.Place(tile.rectTransform, new Vector2(0.5f, 1f), pos, size);
                _tiles[i] = tile;
                TextMeshProUGUI day = UIFactory.Text(tile.rectTransform, "DAY " + (i + 1), 30f, Color.white);
                UIFactory.Place(day.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -28f), new Vector2(220f, 40f));
                Image coin = UIFactory.Image(tile.rectTransform, "Coin", big ? TextureFactory.Icon("chest") : TextureFactory.CoinSprite, Color.white);
                UIFactory.Place(coin.rectTransform, new Vector2(0.5f, 0.5f), big ? new Vector2(-180f, -10f) : new Vector2(0f, 0f), big ? new Vector2(120f, 120f) : new Vector2(90f, 90f));
                _amounts[i] = UIFactory.Text(tile.rectTransform, rewards[i % rewards.Length].ToString(), UITheme.FontBody, Color.white);
                UIFactory.Place(_amounts[i].rectTransform, new Vector2(0.5f, 0f), big ? new Vector2(80f, 80f) : new Vector2(0f, 36f), new Vector2(220f, 56f));
                _checks[i] = UIFactory.Image(tile.rectTransform, "Check", TextureFactory.Icon("check"), UITheme.Green);
                UIFactory.Place(_checks[i].rectTransform, new Vector2(1f, 1f), new Vector2(-34f, -34f), new Vector2(64f, 64f));
            }

            _info = UIFactory.Text(panel, "", UITheme.FontSmall, Color.white, TextAlignmentOptions.Center, false);
            UIFactory.Place(_info.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 220f), new Vector2(800f, 50f));
            _claim = UIFactory.Button(panel, "CLAIM", UITheme.Green, new Vector2(560f, 150f), Claim, "gift");
            UIFactory.Place(_claim.Rect, new Vector2(0.5f, 0f), new Vector2(0f, 110f), new Vector2(560f, 150f));
        }

        public void DebugClaim() => Claim();

        private void Claim()
        {
            int amount = Game.ClaimDailyReward();
            if (amount > 0)
            {
                Vector2 from = RectTransformUtility.WorldToScreenPoint(null, _claim.Rect.position);
                UI.FlyCoins(from, _coins, 10, null, () => _coins.SetTarget(Game.Currency.Balance));
                UI.Toast($"+{amount} coins!");
                StartCoroutine(CloseSoon());
            }
            Refresh();
        }

        private System.Collections.IEnumerator CloseSoon()
        {
            // Let the coins fly to the counter, then close by itself.
            yield return new WaitForSecondsRealtime(1.5f);
            if (gameObject.activeInHierarchy) UI.ClosePopup(this);
        }

        protected override void OnShow()
        {
            _coins.SetImmediate(Game.Currency.Balance);
            Refresh();
        }

        private void Refresh()
        {
            bool can = Game.DailyReward.CanClaim;
            int next = Game.DailyReward.NextStreakDay; // 1-based
            int claimedThrough = can ? next - 1 : next; // tiles already collected in this streak
            for (int i = 0; i < Days; i++)
            {
                int day = i + 1;
                bool done = day <= claimedThrough;
                bool today = can && day == next;
                Color c = today ? UITheme.Orange : done ? UITheme.Darken(UITheme.Blue, 0.7f) : UITheme.Blue;
                _tiles[i].color = c;
                _tiles[i].transform.localScale = today ? Vector3.one * 1.06f : Vector3.one;
                _checks[i].gameObject.SetActive(done);
            }
            _claim.SetInteractable(can);
            _claim.SetText(can ? "CLAIM" : "CLAIMED");
            _info.text = can ? "Log in every day to grow your streak!" : "Come back tomorrow for the next reward.";
        }
    }
}
