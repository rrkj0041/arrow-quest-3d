using System.Collections.Generic;
using ArrowQuest.Audio;
using ArrowQuest.Economy;
using ArrowQuest.Gameplay;
using ArrowQuest.Visuals;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ArrowQuest.UI
{
    /// <summary>Shop popup: power-ups for coins, arrow colour themes for gems.</summary>
    public sealed class ShopUI : UIScreen
    {
        private CoinCounter _coins;
        private TextMeshProUGUI _gems;
        private readonly List<(PowerUp p, TextMeshProUGUI owned)> _powerRows = new List<(PowerUp, TextMeshProUGUI)>();
        private readonly List<(ArrowThemeDef t, UIButton button)> _themeRows = new List<(ArrowThemeDef, UIButton)>();
        private readonly List<(ArrowSkinDef k, UIButton button)> _skinRows = new List<(ArrowSkinDef, UIButton)>();
        private TextMeshProUGUI _freezeOwned;
        private RectTransform[] _tabs;
        private UIButton[] _tabButtons;
        private int _tab;

        public override bool IsPopup => true;

        protected override void Build()
        {
            Image dim = UIFactory.Image(Root, "Dim", null, UITheme.Dim);
            UIFactory.Stretch(dim.rectTransform, -400, -400, -400, -400);
            dim.raycastTarget = true;

            RectTransform panel = UIFactory.Panel(Root, new Vector2(920f, 1500f), UITheme.PanelTop, UITheme.PanelBottom);
            UIFactory.Place(panel, new Vector2(0.5f, 0.5f), new Vector2(0f, -40f), new Vector2(920f, 1500f));
            PopTarget = panel;

            TextMeshProUGUI head = UIFactory.Heading(panel, "SHOP", UITheme.FontTitle, UITheme.Heading);
            UIFactory.Place(head.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -80f), new Vector2(600f, 110f));
            UIButton close = UIFactory.RoundButton(panel, "close", UITheme.Red, 100f, () => Game.CloseShop());
            UIFactory.Place(close.Rect, new Vector2(1f, 1f), new Vector2(-40f, -40f), new Vector2(100f, 100f));

            _coins = UIFactory.CoinPill(panel, new Vector2(0f, 1f), new Vector2(40f, -150f));
            _coins.transform.localScale = Vector3.one * 0.85f;
            _gems = GameplayUI.GemPill(panel, new Vector2(-40f, -150f));

            // Tabs: boosters / colours / skins.
            string[] names = { "BOOSTERS", "COLOURS", "SKINS" };
            _tabs = new RectTransform[names.Length];
            _tabButtons = new UIButton[names.Length];
            for (int i = 0; i < names.Length; i++)
            {
                int idx = i;
                _tabButtons[i] = UIFactory.Button(panel, names[i], UITheme.Blue, new Vector2(270f, 90f), () => SelectTab(idx), null, 34f);
                UIFactory.Place(_tabButtons[i].Rect, new Vector2(0.5f, 1f), new Vector2(-285f + i * 285f, -280f), new Vector2(270f, 90f));
                _tabs[i] = UIFactory.Rect("Tab" + i, panel);
                UIFactory.Stretch(_tabs[i]);
            }

            float y = -400f;
            AddPower(_tabs[0], PowerUp.Hint, "hint", "Hint", "Shows a free arrow", UITheme.Green, ref y);
            AddPower(_tabs[0], PowerUp.Auto, "bolt", "Auto", "Clears a free arrow for you", UITheme.Blue, ref y);
            AddPower(_tabs[0], PowerUp.Eraser, "eraser", "Eraser", "Removes any arrow you tap", UITheme.Red, ref y);
            AddPower(_tabs[0], PowerUp.Wand, "star", ShopManager.WandIsWhoosh ? ShopManager.WhooshName : "Magic Wand", ShopManager.WandIsWhoosh ? "Clears every free arrow at once" : "Clears up to 3 free arrows", UITheme.Pink, ref y);
            AddPower(_tabs[0], PowerUp.Rotate, "undo", "Rotate", "Re-aims an arrow to escape", UITheme.Cyan, ref y);
            AddFreeze(_tabs[0], ref y);

            y = -400f;
            foreach (ArrowThemeDef t in ShopManager.Themes) AddTheme(_tabs[1], t, ref y);
            y = -400f;
            foreach (ArrowSkinDef k in ShopManager.Skins) AddSkin(_tabs[2], k, ref y);
            SelectTab(0);
        }

        private void SelectTab(int i)
        {
            _tab = i;
            for (int t = 0; t < _tabs.Length; t++)
            {
                _tabs[t].gameObject.SetActive(t == i);
                _tabButtons[t].Background.color = t == i ? Color.white : new Color(1f, 1f, 1f, 0.55f);
            }
        }

        private void AddFreeze(RectTransform panel, ref float y)
        {
            RectTransform row = Row(panel, y);
            Image ic = UIFactory.Image(row, "Icon", TextureFactory.Icon("snowflake"), UITheme.Lighten(UITheme.Cyan, 0.3f));
            UIFactory.Place(ic.rectTransform, new Vector2(0f, 0.5f), new Vector2(70f, 0f), new Vector2(80f, 80f));
            TextMeshProUGUI n = UIFactory.Text(row, "Streak Freeze", UITheme.FontBody, Color.white, TextAlignmentOptions.Left);
            UIFactory.Place(n.rectTransform, new Vector2(0f, 0.5f), new Vector2(330f, 20f), new Vector2(420f, 56f));
            TextMeshProUGUI d = UIFactory.Text(row, "Saves a missed day's streak", 26f, UITheme.TextSoft, TextAlignmentOptions.Left);
            UIFactory.Place(d.rectTransform, new Vector2(0f, 0.5f), new Vector2(330f, -24f), new Vector2(420f, 40f));
            _freezeOwned = UIFactory.Text(row, "x0", UITheme.FontBody, UITheme.Gold);
            UIFactory.Place(_freezeOwned.rectTransform, new Vector2(1f, 0.5f), new Vector2(-300f, 0f), new Vector2(110f, 60f));
            UIButton buy = UIFactory.Button(row, ShopManager.StreakFreezePrice.ToString(), UITheme.Green, new Vector2(200f, 96f), BuyFreeze, null, 40f);
            UIFactory.Place(buy.Rect, new Vector2(1f, 0.5f), new Vector2(-130f, 0f), new Vector2(200f, 96f));
            Image coin = UIFactory.Image(buy.Rect, "Coin", TextureFactory.CoinSprite, Color.white);
            UIFactory.Place(coin.rectTransform, new Vector2(0f, 0.5f), new Vector2(30f, 4f), new Vector2(56f, 56f));
            y -= 140f;
        }

        private void BuyFreeze()
        {
            TransactionResult r = Game.Shop.BuyStreakFreeze();
            if (r == TransactionResult.Ok) { Game.Audio.Play(Sfx.Coin); Game.SaveNow(); }
            else
            {
                Game.UI.Toast(r == TransactionResult.ExceedsLimit ? $"You can hold {ShopManager.MaxStreakFreezes} at most" : $"You need {ShopManager.StreakFreezePrice} coins");
                Game.Audio.Play(Sfx.Blocked);
            }
            Refresh();
        }

        private void AddSkin(RectTransform panel, ArrowSkinDef k, ref float y)
        {
            RectTransform row = Row(panel, y, 110f);
            TextMeshProUGUI n = UIFactory.Text(row, k.Name, UITheme.FontBody, Color.white, TextAlignmentOptions.Left);
            UIFactory.Place(n.rectTransform, new Vector2(0f, 0.5f), new Vector2(180f, 0f), new Vector2(300f, 56f));
            string[] heads = { "Pointed head", "Round head", "Square head", "Diamond head", "Double head", "Flat ribbon" };
            TextMeshProUGUI d = UIFactory.Text(row, heads[Mathf.Clamp(k.Head, 0, heads.Length - 1)], 26f, UITheme.TextSoft, TextAlignmentOptions.Left);
            UIFactory.Place(d.rectTransform, new Vector2(0f, 0.5f), new Vector2(470f, 0f), new Vector2(260f, 40f));
            UIButton b = UIFactory.Button(row, "USE", UITheme.Blue, new Vector2(220f, 86f), () => PickSkin(k), null, 34f);
            UIFactory.Place(b.Rect, new Vector2(1f, 0.5f), new Vector2(-140f, 0f), new Vector2(220f, 86f));
            _skinRows.Add((k, b));
            y -= 120f;
        }

        private void PickSkin(ArrowSkinDef k)
        {
            if (Game.Shop.OwnsSkin(k.Id)) Game.Shop.UseSkin(k.Id);
            else
            {
                TransactionResult r = Game.Shop.BuySkin(k.Id);
                if (r != TransactionResult.Ok) { Game.UI.Toast($"You need {k.CoinCost} coins"); Game.Audio.Play(Sfx.Blocked); Refresh(); return; }
                Game.Audio.Play(Sfx.Unlock);
            }
            Game.SaveNow();
            Game.ApplyArrowLook();
            Refresh();
        }

        private void AddPower(RectTransform panel, PowerUp p, string icon, string name, string desc, Color color, ref float y)
        {
            RectTransform row = Row(panel, y);
            Image ic = UIFactory.Image(row, "Icon", TextureFactory.Icon(icon), Color.white);
            UIFactory.Place(ic.rectTransform, new Vector2(0f, 0.5f), new Vector2(70f, 0f), new Vector2(80f, 80f));
            ic.color = UITheme.Lighten(color, 0.2f);
            TextMeshProUGUI n = UIFactory.Text(row, name, UITheme.FontBody, Color.white, TextAlignmentOptions.Left);
            UIFactory.Place(n.rectTransform, new Vector2(0f, 0.5f), new Vector2(330f, 20f), new Vector2(420f, 56f));
            TextMeshProUGUI d = UIFactory.Text(row, desc, 26f, UITheme.TextSoft, TextAlignmentOptions.Left);
            UIFactory.Place(d.rectTransform, new Vector2(0f, 0.5f), new Vector2(330f, -24f), new Vector2(420f, 40f));
            TextMeshProUGUI owned = UIFactory.Text(row, "x0", UITheme.FontBody, UITheme.Gold);
            UIFactory.Place(owned.rectTransform, new Vector2(1f, 0.5f), new Vector2(-300f, 0f), new Vector2(110f, 60f));
            UIButton buy = UIFactory.Button(row, ShopManager.PriceOf(p).ToString(), UITheme.Green, new Vector2(200f, 96f), () => Buy(p), null, 40f);
            UIFactory.Place(buy.Rect, new Vector2(1f, 0.5f), new Vector2(-130f, 0f), new Vector2(200f, 96f));
            Image coin = UIFactory.Image(buy.Rect, "Coin", TextureFactory.CoinSprite, Color.white);
            UIFactory.Place(coin.rectTransform, new Vector2(0f, 0.5f), new Vector2(30f, 4f), new Vector2(56f, 56f));
            _powerRows.Add((p, owned));
            y -= 140f;
        }

        private void AddTheme(RectTransform panel, ArrowThemeDef t, ref float y)
        {
            RectTransform row = Row(panel, y, 110f);
            TextMeshProUGUI n = UIFactory.Text(row, t.Name, UITheme.FontBody, Color.white, TextAlignmentOptions.Left);
            UIFactory.Place(n.rectTransform, new Vector2(0f, 0.5f), new Vector2(140f, 0f), new Vector2(220f, 56f));
            for (int i = 0; i < t.Colors.Length; i++)
            {
                Image sw = UIFactory.Image(row, "Swatch", TextureFactory.RoundedRect, PuzzleManager.Hex(t.Colors[i]), true);
                UIFactory.Place(sw.rectTransform, new Vector2(0f, 0.5f), new Vector2(290f + i * 50f, 0f), new Vector2(40f, 56f));
            }
            UIButton b = UIFactory.Button(row, "USE", UITheme.Blue, new Vector2(220f, 86f), () => PickTheme(t), null, 36f);
            UIFactory.Place(b.Rect, new Vector2(1f, 0.5f), new Vector2(-140f, 0f), new Vector2(220f, 86f));
            _themeRows.Add((t, b));
            y -= 120f;
        }

        private static RectTransform Row(RectTransform panel, float y, float h = 126f)
        {
            RectTransform row = UIFactory.Rect("Row", panel);
            UIFactory.Place(row, new Vector2(0.5f, 1f), new Vector2(0f, y), new Vector2(840f, h));
            Image bg = UIFactory.Image(row, "Bg", TextureFactory.RoundedRect, UITheme.PanelDark, true);
            UIFactory.Stretch(bg.rectTransform);
            return row;
        }

        private void Buy(PowerUp p)
        {
            TransactionResult r = Game.Shop.BuyPowerUp(p);
            if (r == TransactionResult.Ok) { Game.Audio.Play(Sfx.Coin); Game.SaveNow(); }
            else { Game.UI.Toast($"You need {ShopManager.PriceOf(p)} coins"); Game.Audio.Play(Sfx.Blocked); }
            Refresh();
        }

        private void PickTheme(ArrowThemeDef t)
        {
            if (Game.Shop.OwnsTheme(t.Id)) Game.Shop.UseTheme(t.Id);
            else
            {
                TransactionResult r = Game.Shop.BuyTheme(t.Id);
                if (r != TransactionResult.Ok) { Game.UI.Toast($"You need {t.GemCost} gems. Earn gems with 3-star clears!"); Game.Audio.Play(Sfx.Blocked); Refresh(); return; }
                Game.Audio.Play(Sfx.Unlock);
            }
            Game.SaveNow();
            Game.ApplyArrowLook();
            Refresh();
        }

        protected override void OnShow()
        {
            _coins.SetImmediate(Game.Currency.Balance);
            Refresh();
        }

        private void Refresh()
        {
            _coins.SetTarget(Game.Currency.Balance);
            _gems.text = Game.Shop.Gems.ToString();
            foreach (var (p, owned) in _powerRows) owned.text = "x" + Game.Shop.Owned(p);
            foreach (var (t, b) in _themeRows)
            {
                bool inUse = Game.Shop.CurrentTheme.Id == t.Id;
                b.SetText(inUse ? "IN USE" : Game.Shop.OwnsTheme(t.Id) ? "USE" : t.GemCost + " GEMS");
                b.SetInteractable(!inUse);
            }
            foreach (var (k, b) in _skinRows)
            {
                bool inUse = Game.Shop.CurrentSkin.Id == k.Id;
                b.SetText(inUse ? "IN USE" : Game.Shop.OwnsSkin(k.Id) ? "USE" : k.CoinCost + " COINS");
                b.SetInteractable(!inUse);
            }
            if (_freezeOwned != null) _freezeOwned.text = "x" + Game.Shop.StreakFreezes;
        }

        public override bool OnBack()
        {
            Game.CloseShop();
            return true;
        }
    }
}
