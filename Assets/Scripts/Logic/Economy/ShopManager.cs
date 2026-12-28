using System;
using System.Collections.Generic;
using ArrowQuest.Data;
using ArrowQuest.Snake;

namespace ArrowQuest.Economy
{
    /// <summary>Boosters. Wand removes up to 3 free arrows at once; Rotate turns a tapped arrow to a clear direction.</summary>
    public enum PowerUp { Hint, Auto, Eraser, Wand, Rotate }

    /// <summary>An arrow style (head shape and body look), bought with coins.</summary>
    public sealed class ArrowSkinDef
    {
        public string Id, Name;
        public int CoinCost;
        /// <summary>Head shape: 0 cone, 1 ball, 2 block, 3 diamond, 4 double chevron, 5 flat blade.</summary>
        public int Head;
        /// <summary>Tube thickness multiplier.</summary>
        public float Thickness = 1f;
        /// <summary>Flattened ribbon body instead of a round tube.</summary>
        public bool Ribbon;
    }

    /// <summary>An arrow colour palette; classic is free, the rest cost gems.</summary>
    public sealed class ArrowThemeDef
    {
        public string Id, Name;
        public int GemCost;
        public uint[] Colors; // 0xRRGGBB
    }

    /// <summary>
    /// Gems, the power-up bag and arrow colour themes (Slinqo's shop). Coins buy power-ups and
    /// hearts; gems buy hearts and themes. Gems are only earned (first 3-star clear: +1,
    /// first clear of every 10th level: +5), each through a one-time claim key.
    /// </summary>
    public sealed class ShopManager
    {
        public const int HintPrice = 30, AutoPrice = 50, EraserPrice = 60, HeartCoinPrice = 50, HeartGemPrice = 2;
        /// <summary>Price to take back the heart lost on a wrong tap (cheaper than a revive).</summary>
        public const int BuyBackPrice = 30;
        public const int MaxGems = 1000000;

        public static readonly ArrowThemeDef[] Themes =
        {
            new ArrowThemeDef { Id = "classic", Name = "Classic", GemCost = 0, Colors = new uint[] { 0xF03E3E, 0x1C7ED6, 0xF59F00, 0x7048E8, 0x0CA678, 0xE8590C } },
            new ArrowThemeDef { Id = "ocean", Name = "Ocean", GemCost = 15, Colors = new uint[] { 0x1864AB, 0x0B7285, 0x087F5B, 0x364FC7, 0x1098AD, 0x5C7CFA } },
            new ArrowThemeDef { Id = "candy", Name = "Candy", GemCost = 15, Colors = new uint[] { 0xD6336C, 0xAE3EC9, 0xF76707, 0xE64980, 0x7048E8, 0xF59F00 } },
            new ArrowThemeDef { Id = "forest", Name = "Forest", GemCost = 15, Colors = new uint[] { 0x2B8A3E, 0x5C940D, 0x862E9C, 0xE67700, 0x0B7285, 0xC92A2A } },
            new ArrowThemeDef { Id = "neon", Name = "Neon", GemCost = 25, Colors = new uint[] { 0xFF2E93, 0x00D2FF, 0xC6FF00, 0xFF9100, 0xB388FF, 0x00E676 } },
        };

        private readonly PlayerData _data;
        private readonly CurrencyManager _coins;

        public event Action Changed;

        public ShopManager(PlayerData data, CurrencyManager coins)
        {
            _data = data ?? throw new ArgumentNullException(nameof(data));
            _coins = coins ?? throw new ArgumentNullException(nameof(coins));
        }

        public int Gems => _data.Gems;

        /// <summary>In the Slinqo Sample the Wand slot is "Whoosh": one press clears every arrow that is free at that moment.</summary>
        public static bool WandIsWhoosh;
        public const string WhooshName = "Whoosh";
        public const int WhooshPrice = 150;
        public static string NameOf(PowerUp p) => p == PowerUp.Wand && WandIsWhoosh ? WhooshName : p.ToString();

        public const int WandPrice = 90, RotatePrice = 40, StreakFreezePrice = 150, MaxStreakFreezes = 2;

        public static readonly ArrowSkinDef[] Skins =
        {
            new ArrowSkinDef { Id = "classic", Name = "Classic", CoinCost = 0, Head = 0 },
            new ArrowSkinDef { Id = "bubble", Name = "Bubble", CoinCost = 300, Head = 1, Thickness = 1.15f },
            new ArrowSkinDef { Id = "blocky", Name = "Blocky", CoinCost = 400, Head = 2 },
            new ArrowSkinDef { Id = "gem", Name = "Crystal", CoinCost = 500, Head = 3, Thickness = 0.9f },
            new ArrowSkinDef { Id = "jet", Name = "Jet", CoinCost = 600, Head = 4 },
            new ArrowSkinDef { Id = "ribbon", Name = "Ribbon", CoinCost = 800, Head = 5, Ribbon = true },
        };

        public static int PriceOf(PowerUp p)
        {
            switch (p)
            {
                case PowerUp.Hint: return HintPrice;
                case PowerUp.Auto: return AutoPrice;
                case PowerUp.Eraser: return EraserPrice;
                case PowerUp.Wand: return WandIsWhoosh ? WhooshPrice : WandPrice;
                default: return RotatePrice;
            }
        }

        public int Owned(PowerUp p)
        {
            switch (p)
            {
                case PowerUp.Hint: return _data.InvHint;
                case PowerUp.Auto: return _data.InvAuto;
                case PowerUp.Eraser: return _data.InvEraser;
                case PowerUp.Wand: return _data.InvWand;
                default: return _data.InvRotate;
            }
        }

        private void SetOwned(PowerUp p, int v)
        {
            v = Math.Max(0, v);
            switch (p)
            {
                case PowerUp.Hint: _data.InvHint = v; break;
                case PowerUp.Auto: _data.InvAuto = v; break;
                case PowerUp.Eraser: _data.InvEraser = v; break;
                case PowerUp.Wand: _data.InvWand = v; break;
                default: _data.InvRotate = v; break;
            }
        }

        // ---- streak freeze ----
        public int StreakFreezes => _data.StreakFreezes;

        /// <summary>Keeps the daily-challenge streak alive over one missed day. At most 2 held.</summary>
        public TransactionResult BuyStreakFreeze()
        {
            if (_data.StreakFreezes >= MaxStreakFreezes) return TransactionResult.ExceedsLimit;
            TransactionResult r = _coins.Spend(StreakFreezePrice, SpendReason.Other);
            if (r != TransactionResult.Ok) return r;
            _data.StreakFreezes++;
            Changed?.Invoke();
            return TransactionResult.Ok;
        }

        // ---- skins ----
        public static ArrowSkinDef Skin(string id)
        {
            foreach (ArrowSkinDef k in Skins) if (k.Id == id) return k;
            return Skins[0];
        }

        public ArrowSkinDef CurrentSkin => Skin(_data.ArrowSkin);
        public bool OwnsSkin(string id) => id == "classic" || _data.ClaimedRewards.Contains("skin:" + id);

        public TransactionResult BuySkin(string id)
        {
            ArrowSkinDef k = Skin(id);
            if (k.Id != id) return TransactionResult.NotEligible;
            if (OwnsSkin(id)) return TransactionResult.AlreadyClaimed;
            TransactionResult r = _coins.Spend(k.CoinCost, SpendReason.Other);
            if (r != TransactionResult.Ok) return r;
            _data.ClaimedRewards.Add("skin:" + id);
            _data.ArrowSkin = id;
            Changed?.Invoke();
            return TransactionResult.Ok;
        }

        public bool UseSkin(string id)
        {
            if (!OwnsSkin(id)) return false;
            _data.ArrowSkin = id;
            Changed?.Invoke();
            return true;
        }

        public TransactionResult BuyPowerUp(PowerUp p)
        {
            TransactionResult r = _coins.Spend(PriceOf(p), SpendReason.Other);
            if (r != TransactionResult.Ok) return r;
            SetOwned(p, Owned(p) + 1);
            Changed?.Invoke();
            return TransactionResult.Ok;
        }

        /// <summary>Uses one from the bag. Returns false if the bag is empty.</summary>
        public bool ConsumeOwned(PowerUp p)
        {
            if (Owned(p) <= 0) return false;
            SetOwned(p, Owned(p) - 1);
            Changed?.Invoke();
            return true;
        }

        public const int FullLivesPrice = 150;
        public TransactionResult BuyFullLives() => _coins.Spend(FullLivesPrice, SpendReason.Other);

        public TransactionResult BuyHeartWithCoins() => _coins.Spend(HeartCoinPrice, SpendReason.Other);

        public TransactionResult BuyBackHeart() => _coins.Spend(BuyBackPrice, SpendReason.Other);

        public TransactionResult BuyHeartWithGems() => SpendGems(HeartGemPrice);

        public TransactionResult SpendGems(int amount)
        {
            if (amount <= 0) return TransactionResult.InvalidAmount;
            if (_data.Gems < amount) return TransactionResult.InsufficientFunds;
            _data.Gems -= amount;
            Changed?.Invoke();
            return TransactionResult.Ok;
        }

        public TransactionResult EarnGems(int amount, string claimKey)
        {
            if (amount <= 0 || amount > 100) return TransactionResult.InvalidAmount;
            if (!string.IsNullOrEmpty(claimKey) && !_data.ClaimedRewards.Add(claimKey)) return TransactionResult.AlreadyClaimed;
            _data.Gems = Math.Min(MaxGems, _data.Gems + amount);
            Changed?.Invoke();
            return TransactionResult.Ok;
        }

        /// <summary>Gems for a finished level (Slinqo rules). Safe to call on every win: claims are one-time.</summary>
        public int GrantLevelGems(int level, int stars, bool replay = false)
        {
            int gems = 0;
            if (level <= 0) return 0;
            if (stars >= 3 && EarnGems(1, replay ? null : $"gem:3star:{level}") == TransactionResult.Ok) gems += 1;
            if (level % 10 == 0 && EarnGems(5, replay ? null : $"gem:tenth:{level}") == TransactionResult.Ok) gems += 5;
            int tagGems = LevelTags.BonusGems(LevelTags.Of(level));
            if (tagGems > 0 && EarnGems(tagGems, replay ? null : $"gem:tag:{level}") == TransactionResult.Ok) gems += tagGems;
            return gems;
        }

        // ---- themes ----
        public static ArrowThemeDef Theme(string id)
        {
            foreach (ArrowThemeDef t in Themes) if (t.Id == id) return t;
            return Themes[0];
        }

        public ArrowThemeDef CurrentTheme => Theme(_data.ArrowTheme);
        public bool OwnsTheme(string id) => id == "classic" || _data.ClaimedRewards.Contains("theme:" + id);

        public TransactionResult BuyTheme(string id)
        {
            ArrowThemeDef t = Theme(id);
            if (t.Id != id) return TransactionResult.NotEligible;
            if (OwnsTheme(id)) return TransactionResult.AlreadyClaimed;
            TransactionResult r = SpendGems(t.GemCost);
            if (r != TransactionResult.Ok) return r;
            _data.ClaimedRewards.Add("theme:" + id);
            _data.ArrowTheme = id;
            Changed?.Invoke();
            return TransactionResult.Ok;
        }

        public bool UseTheme(string id)
        {
            if (!OwnsTheme(id)) return false;
            _data.ArrowTheme = id;
            Changed?.Invoke();
            return true;
        }
    }
}
