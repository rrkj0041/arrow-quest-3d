using System;
using System.Collections.Generic;
using ArrowQuest.Data;

namespace ArrowQuest.Economy
{
    public enum PowerUp { Hint, Auto, Eraser }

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

        public static int PriceOf(PowerUp p) => p == PowerUp.Hint ? HintPrice : p == PowerUp.Auto ? AutoPrice : EraserPrice;

        public int Owned(PowerUp p) => p == PowerUp.Hint ? _data.InvHint : p == PowerUp.Auto ? _data.InvAuto : _data.InvEraser;

        private void SetOwned(PowerUp p, int v)
        {
            v = Math.Max(0, v);
            if (p == PowerUp.Hint) _data.InvHint = v;
            else if (p == PowerUp.Auto) _data.InvAuto = v;
            else _data.InvEraser = v;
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

        public TransactionResult BuyHeartWithCoins() => _coins.Spend(HeartCoinPrice, SpendReason.Other);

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
        public int GrantLevelGems(int level, int stars)
        {
            int gems = 0;
            if (level <= 0) return 0;
            if (stars >= 3 && EarnGems(1, $"gem:3star:{level}") == TransactionResult.Ok) gems += 1;
            if (level % 10 == 0 && EarnGems(5, $"gem:tenth:{level}") == TransactionResult.Ok) gems += 5;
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
