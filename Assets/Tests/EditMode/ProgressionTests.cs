using System;
using ArrowQuest.Data;
using ArrowQuest.Economy;
using ArrowQuest.Progression;
using NUnit.Framework;

namespace ArrowQuest.Tests
{
    public class EconomyTests
    {
        private PlayerData _data;
        private CurrencyManager _currency;
        private RewardManager _rewards;
        private EconomyConfig _config;

        [SetUp]
        public void SetUp()
        {
            _data = SaveSystem.CreateNew();
            _config = new EconomyConfig();
            _currency = new CurrencyManager(_data, _config);
            _rewards = new RewardManager(_currency, _config);
        }

        [Test]
        public void NewPlayer_Starts_With100Coins()
        {
            Assert.AreEqual(100, _currency.Balance);
        }

        [Test]
        public void LevelReward_GrantsBasePlusStarBonuses()
        {
            LevelDefinition def = LevelCatalog.Build(5);
            RewardBreakdown r = _rewards.GrantLevelReward(def, 3);
            Assert.AreEqual(30, r.BaseCoins);
            Assert.AreEqual(def.TwoStarBonus, r.TwoStarCoins);
            Assert.AreEqual(def.ThreeStarBonus, r.ThreeStarCoins);
            Assert.AreEqual(100 + r.Total, _currency.Balance);
        }

        [Test]
        public void ReplayingLevel_DoesNotPayTwice()
        {
            LevelDefinition def = LevelCatalog.Build(5);
            _rewards.GrantLevelReward(def, 3);
            long after = _currency.Balance;
            RewardBreakdown again = _rewards.GrantLevelReward(def, 3);
            Assert.AreEqual(0, again.Total);
            Assert.AreEqual(after, _currency.Balance);
        }

        [Test]
        public void ImprovingStars_PaysOnlyTheNewBonus()
        {
            LevelDefinition def = LevelCatalog.Build(5);
            _rewards.GrantLevelReward(def, 1);
            RewardBreakdown better = _rewards.GrantLevelReward(def, 3);
            Assert.AreEqual(0, better.BaseCoins);
            Assert.AreEqual(def.TwoStarBonus + def.ThreeStarBonus, better.Total);
        }

        [Test]
        public void Spend_FailsWithoutFunds_AndNeverGoesNegative()
        {
            Assert.AreEqual(TransactionResult.InsufficientFunds, _currency.Spend(1000, SpendReason.Hint));
            Assert.AreEqual(100, _currency.Balance);
            Assert.AreEqual(TransactionResult.Ok, _currency.Spend(25, SpendReason.Hint));
            Assert.AreEqual(75, _currency.Balance);
        }

        [Test]
        public void ClaimKeys_PreventDuplicateClaims()
        {
            Assert.AreEqual(TransactionResult.Ok, _currency.Earn(50, CoinSource.Milestone, "test:key"));
            Assert.AreEqual(TransactionResult.AlreadyClaimed, _currency.Earn(50, CoinSource.Milestone, "test:key"));
            Assert.AreEqual(150, _currency.Balance);
        }

        [Test]
        public void Chest_RequiresStars_AndOpensOnce()
        {
            Assert.AreEqual(TransactionResult.NotEligible, _rewards.ClaimChest(0, 0, RewardManager.ChestStars[0] - 1));
            Assert.AreEqual(TransactionResult.Ok, _rewards.ClaimChest(0, 0, RewardManager.ChestStars[0]));
            Assert.AreEqual(TransactionResult.AlreadyClaimed, _rewards.ClaimChest(0, 0, 60));
        }

        [Test]
        public void DailyChallenge_PaysOncePerDate()
        {
            Assert.AreEqual(TransactionResult.Ok, _rewards.GrantDailyChallenge("2026-12-17"));
            Assert.AreEqual(TransactionResult.AlreadyClaimed, _rewards.GrantDailyChallenge("2026-12-17"));
            Assert.AreEqual(TransactionResult.Ok, _rewards.GrantDailyChallenge("2026-12-18"));
        }
    }

    public class DailyRewardTests
    {
        [Test]
        public void ClaimOncePerDay_StreakGrows_AndResetsAfterMissedDay()
        {
            PlayerData data = SaveSystem.CreateNew();
            var config = new EconomyConfig();
            var currency = new CurrencyManager(data, config);
            var clock = new ManualClock(new DateTime(2026, 12, 17, 10, 0, 0));
            var daily = new DailyRewardManager(data, currency, config, clock);

            Assert.IsTrue(daily.CanClaim);
            Assert.AreEqual(DailyClaimResult.Ok, daily.Claim(out int a1));
            Assert.AreEqual(config.DailyRewards[0], a1);
            Assert.IsFalse(daily.CanClaim);
            Assert.AreEqual(DailyClaimResult.AlreadyClaimedToday, daily.Claim(out _));

            clock.Advance(TimeSpan.FromDays(1));
            Assert.AreEqual(DailyClaimResult.Ok, daily.Claim(out int a2));
            Assert.AreEqual(config.DailyRewards[1], a2);

            clock.Advance(TimeSpan.FromDays(3)); // missed days
            Assert.AreEqual(1, daily.NextStreakDay);
        }

        [Test]
        public void ClockMovedBackwards_CannotClaim()
        {
            PlayerData data = SaveSystem.CreateNew();
            var config = new EconomyConfig();
            var clock = new ManualClock(new DateTime(2026, 12, 17));
            var daily = new DailyRewardManager(data, new CurrencyManager(data, config), config, clock);
            daily.Claim(out _);
            clock.Now = new DateTime(2026, 12, 10);
            Assert.IsFalse(daily.CanClaim);
            Assert.AreNotEqual(DailyClaimResult.Ok, daily.Claim(out _));
        }
    }

    public class ProgressTests
    {
        [Test]
        public void OnlyLevelOne_IsUnlockedAtStart()
        {
            var p = new ProgressManager(SaveSystem.CreateNew());
            Assert.IsTrue(p.IsLevelUnlocked(1));
            Assert.IsFalse(p.IsLevelUnlocked(2));
            Assert.IsTrue(p.IsWorldUnlocked(0));
            Assert.IsFalse(p.IsWorldUnlocked(1));
        }

        [Test]
        public void Completing_UnlocksNextLevel_AndKeepsBestStars()
        {
            PlayerData d = SaveSystem.CreateNew();
            var p = new ProgressManager(d);
            CompletionResult r = p.RecordCompletion(1, 2);
            Assert.IsTrue(r.FirstCompletion);
            Assert.IsTrue(r.UnlockedNextLevel);
            Assert.IsTrue(p.IsLevelUnlocked(2));
            p.RecordCompletion(1, 3);
            p.RecordCompletion(1, 1);
            Assert.AreEqual(3, p.GetStars(1));
            Assert.Throws<InvalidOperationException>(() => p.RecordCompletion(5, 3));
        }

        [Test]
        public void FinishingWorld_UnlocksNextWorld()
        {
            PlayerData d = SaveSystem.CreateNew();
            var p = new ProgressManager(d);
            CompletionResult last = default;
            for (int n = 1; n <= LevelCatalog.LevelsInWorld(0); n++) last = p.RecordCompletion(n, 3);
            Assert.IsTrue(last.CompletedWorld);
            Assert.IsTrue(last.UnlockedNextWorld);
            Assert.IsTrue(p.IsWorldUnlocked(1));
            Assert.AreEqual(1f, p.WorldCompletion(0), 1e-4);
            Assert.AreEqual(LevelCatalog.LevelsInWorld(0) * 3, p.StarsInWorld(0));
        }

        [Test]
        public void Achievements_UnlockOnce_AndPayCoins()
        {
            PlayerData d = SaveSystem.CreateNew();
            var config = new EconomyConfig();
            var currency = new CurrencyManager(d, config);
            var ach = new AchievementManager(d, new RewardManager(currency, config));
            new ProgressManager(d).RecordCompletion(1, 3);
            d.TotalLevelsCompleted = Math.Max(1, d.TotalLevelsCompleted);
            var first = ach.Evaluate();
            Assert.IsTrue(first.Exists(a => a.Id == "first_puzzle"));
            Assert.IsTrue(ach.IsUnlocked("first_puzzle"));
            Assert.Greater(currency.Balance, 100);
            Assert.IsFalse(ach.Evaluate().Exists(a => a.Id == "first_puzzle"));
        }
    }

    public class SaveTests
    {
        [Test]
        public void SaveAndLoad_RoundTrips()
        {
            var storage = new MemorySaveStorage();
            var save = new SaveSystem(storage);
            PlayerData d = SaveSystem.CreateNew();
            d.Coins = 777;
            d.HighestUnlockedLevel = 12;
            d.LevelStars[1] = 3;
            d.LevelStars[2] = 2;
            d.ClaimedRewards.Add("level:1:complete");
            d.Settings.MusicOn = false;
            d.TutorialCompleted = true;
            Assert.IsTrue(save.Save(d));

            PlayerData loaded = new SaveSystem(storage).Load();
            Assert.AreEqual(777, loaded.Coins);
            Assert.AreEqual(12, loaded.HighestUnlockedLevel);
            Assert.AreEqual(3, loaded.GetStars(1));
            Assert.AreEqual(2, loaded.GetStars(2));
            Assert.IsTrue(loaded.ClaimedRewards.Contains("level:1:complete"));
            Assert.IsFalse(loaded.Settings.MusicOn);
            Assert.IsTrue(loaded.TutorialCompleted);
        }

        [Test]
        public void CorruptPrimary_FallsBackToBackup()
        {
            var storage = new MemorySaveStorage();
            var save = new SaveSystem(storage);
            PlayerData d = SaveSystem.CreateNew();
            d.Coins = 300;
            save.Save(d);
            d.Coins = 400;
            save.Save(d); // first save becomes the backup
            storage.Files[SaveSystem.PrimaryFile] = "{ broken";
            var loader = new SaveSystem(storage);
            PlayerData loaded = loader.Load();
            Assert.AreEqual(LoadSource.Backup, loader.LastLoadSource);
            Assert.AreEqual(300, loaded.Coins);
        }

        [Test]
        public void EmptyStorage_GivesFreshPlayer()
        {
            var loader = new SaveSystem(new MemorySaveStorage());
            PlayerData d = loader.Load();
            Assert.AreEqual(LoadSource.NewPlayer, loader.LastLoadSource);
            Assert.AreEqual(100, d.Coins);
            Assert.AreEqual(1, d.HighestUnlockedLevel);
        }
    }
}
