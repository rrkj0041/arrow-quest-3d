using System;
using ArrowQuest.Data;
using ArrowQuest.Economy;
using ArrowQuest.Progression;
using ArrowQuest.Snake;
using NUnit.Framework;

namespace ArrowQuest.Tests
{
    /// <summary>Tests for the 2.1 features: special levels, path preview, boosters, daily streak, weekly event, Time Attack, achievements, cloud merge.</summary>
    public class FeatureTests
    {
        private sealed class FixedClock : IClock
        {
            public DateTime Now { get; set; }
            public DateTime UtcNow => Now.ToUniversalTime();
        }

        private PlayerData _data;
        private CurrencyManager _coins;
        private ShopManager _shop;
        private RewardManager _rewards;
        private FixedClock _clock;

        [SetUp]
        public void SetUp()
        {
            _data = new PlayerData { Coins = 1000 };
            var eco = new EconomyConfig();
            _coins = new CurrencyManager(_data, eco);
            _shop = new ShopManager(_data, _coins);
            _rewards = new RewardManager(_coins, eco);
            _clock = new FixedClock { Now = new DateTime(2026, 12, 14, 10, 0, 0) }; // a Monday
        }

        [Test]
        public void LevelTags_FollowThePattern()
        {
            Assert.AreEqual(LevelTag.None, LevelTags.Of(3));     // first area: no tags but the boss
            Assert.AreEqual(LevelTag.Boss, LevelTags.Of(10));
            Assert.AreEqual(LevelTag.Hard, LevelTags.Of(13));
            Assert.AreEqual(LevelTag.SuperHard, LevelTags.Of(16));
            Assert.AreEqual(LevelTag.None, LevelTags.Of(18));
            Assert.AreEqual(LevelTag.Extreme, LevelTags.Of(28));
            Assert.AreEqual(LevelTag.SuperExtreme, LevelTags.Of(50));
            Assert.AreEqual(LevelTag.SuperExtreme, LevelTags.Of(100));
            Assert.AreEqual(LevelTag.Boss, LevelTags.Of(990));
        }

        [Test]
        public void TaggedLevels_AreBiggerHarderAndStillSolvable()
        {
            foreach (int level in new[] { 10, 13, 16, 28, 50, 100, 338, 650, 950 })
            {
                SnakeConfig plain = SnakeConfig.For(level, LevelTag.None), tagged = SnakeConfig.For(level);
                Assert.Greater(tagged.N, plain.N - 1, "level " + level);
                Assert.LessOrEqual(tagged.N, SnakeConfig.MaxBoard);
                SnakeLevel lv = SnakeGenerator.Generate(level);
                Assert.AreEqual(tagged.N, lv.N);
                Assert.IsTrue(SnakeBoard.Solvable(lv), "level " + level + " not solvable");
            }
            Assert.AreEqual(2, SnakeConfig.For(28).Hearts);
            Assert.AreEqual(1, SnakeConfig.For(50).Hearts);
        }

        [Test]
        public void TaggedLevels_PayMore()
        {
            LevelDefinition plain = LevelCatalog.Build(12), boss = LevelCatalog.Build(50);
            Assert.AreEqual(plain.CoinReward, _rewards.Calculate(plain, 1).BaseCoins);
            Assert.AreEqual(boss.CoinReward * 10, _rewards.Calculate(boss, 1).BaseCoins);
            Assert.AreEqual(1 + 5 + 5, _shop.GrantLevelGems(50, 3)); // 3 stars, tenth level, Super Extreme
        }

        [Test]
        public void PathPreview_ListsBlockersAndClearPaths()
        {
            var board = new SnakeBoard(SnakeGenerator.Generate(40));
            bool sawBlocked = false, sawClear = false;
            foreach (int id in board.LiveIds)
            {
                SnakePath path = board.PathOf(id);
                Assert.AreEqual(board.IsFree(id), path.Clear, "arrow " + id);
                if (!path.Clear)
                {
                    sawBlocked = true;
                    Assert.AreEqual(board.Blocker(board.Get(id)).Value.id, path.Blockers[0]);
                }
                else sawClear = true;
            }
            Assert.IsTrue(sawBlocked && sawClear);
        }

        [Test]
        public void BuyBackHeart_RestoresAHeartButNotStars()
        {
            var board = new SnakeBoard(SnakeGenerator.Generate(20));
            int blocked = 0;
            foreach (int id in board.LiveIds) if (!board.IsFree(id)) { blocked = id; break; }
            Assert.IsFalse(board.CanBuyBack);
            board.Tap(blocked, out _);
            Assert.IsTrue(board.CanBuyBack);
            int stars = board.Stars;
            Assert.IsTrue(board.BuyBackHeart());
            Assert.AreEqual(board.MaxHearts, board.Hearts);
            Assert.AreEqual(stars, board.Stars);
            Assert.IsFalse(board.CanBuyBack);
        }

        [Test]
        public void Rotate_TurnsToAClearDirection_WithoutChangingTheLevel()
        {
            SnakeLevel lv = SnakeGenerator.Generate(60);
            var board = new SnakeBoard(lv);
            int turned = 0;
            foreach (int id in board.LiveIds)
            {
                if (board.IsFree(id)) continue;
                SnakeDir before = board.Get(id).Dir;
                if (!board.Rotate(id, out SnakeDir d)) continue;
                Assert.AreNotEqual(before, d);
                Assert.AreEqual(d, board.DirOf(id));
                Assert.IsTrue(board.IsFree(id));
                Assert.AreEqual(before, board.Get(id).Dir, "level data must not change");
                turned++;
                break;
            }
            Assert.AreEqual(1, turned);
        }

        [Test]
        public void Boosters_AndSkins_CanBeBought()
        {
            Assert.AreEqual(1, _shop.Owned(PowerUp.Wand));
            Assert.AreEqual(1, _shop.Owned(PowerUp.Rotate));
            Assert.AreEqual(TransactionResult.Ok, _shop.BuyPowerUp(PowerUp.Wand));
            Assert.AreEqual(2, _shop.Owned(PowerUp.Wand));
            Assert.AreEqual(TransactionResult.Ok, _shop.BuySkin("bubble"));
            Assert.AreEqual("bubble", _shop.CurrentSkin.Id);
            Assert.AreEqual(TransactionResult.AlreadyClaimed, _shop.BuySkin("bubble"));
            Assert.AreEqual(TransactionResult.Ok, _shop.BuyStreakFreeze());
            Assert.AreEqual(TransactionResult.Ok, _shop.BuyStreakFreeze());
            Assert.AreEqual(TransactionResult.ExceedsLimit, _shop.BuyStreakFreeze());
        }

        [Test]
        public void DailyChallenge_StreakGrowsPaysGemsAndResets()
        {
            var daily = new DailyChallengeManager(_data, _rewards, _clock, _shop);
            DailyChallengeResult r1 = daily.Complete();
            Assert.AreEqual(1, r1.Streak);
            Assert.AreEqual(100, r1.Coins);
            Assert.AreEqual(2, r1.Gems);
            Assert.AreEqual(0, daily.Complete().Coins); // once a day

            for (int day = 2; day <= 7; day++)
            {
                _clock.Now = _clock.Now.AddDays(1);
                DailyChallengeResult r = daily.Complete();
                Assert.AreEqual(day, r.Streak);
                Assert.AreEqual(100 + 20 * (day - 1), r.Coins);
                Assert.AreEqual(day == 7 ? 7 : 2, r.Gems);
            }
            _clock.Now = _clock.Now.AddDays(2); // missed a day, no freeze
            Assert.AreEqual(0, daily.CurrentStreak);
            Assert.AreEqual(1, daily.Complete().Streak);
            Assert.AreEqual(7, _data.BestDailyStreak);
        }

        [Test]
        public void DailyChallenge_StreakFreezeCoversAMissedDay()
        {
            var daily = new DailyChallengeManager(_data, _rewards, _clock, _shop);
            daily.Complete();
            _shop.BuyStreakFreeze();
            _clock.Now = _clock.Now.AddDays(2);
            Assert.AreEqual(1, daily.CurrentStreak);
            DailyChallengeResult r = daily.Complete();
            Assert.AreEqual(2, r.Streak);
            Assert.AreEqual(1, r.FreezesUsed);
            Assert.AreEqual(0, _data.StreakFreezes);
        }

        [Test]
        public void WeeklyEvent_InOrder_PaysOnce_AndResetsNextWeek()
        {
            var weekly = new WeeklyEventManager(_data, _rewards, _shop, _clock);
            Assert.AreEqual(7, weekly.DaysLeft);
            Assert.AreEqual((0, 0), weekly.Complete(2)); // out of order
            for (int i = 0; i < WeeklyEventManager.LevelsPerWeek; i++)
            {
                var (coins, gems) = weekly.Complete(i);
                Assert.AreEqual(WeeklyEventManager.CoinsPerLevel, coins);
                Assert.AreEqual(i == 4 ? WeeklyEventManager.FinalGems : 0, gems);
            }
            Assert.IsTrue(weekly.AllCleared);
            Assert.AreEqual(1, _data.WeeklyEventsCompleted);
            _clock.Now = _clock.Now.AddDays(7);
            Assert.AreEqual(0, weekly.Cleared);
            for (int i = 0; i < 5; i++)
            {
                int lvl = WeeklyEventManager.BoardLevel(weekly.WeekIndex, i);
                Assert.That(lvl, Is.InRange(1, SnakeConfig.MaxLevel));
            }
        }

        [Test]
        public void TimeAttack_ScoresCombosPenaltiesAndBoards()
        {
            var ta = new TimeAttackSession(5);
            SnakeLevel first = ta.NextBoard();
            Assert.AreEqual(6, first.N);
            Assert.IsTrue(SnakeBoard.Solvable(first));
            Assert.AreEqual(10, ta.OnRemoved());
            ta.Tick(0.5f);
            Assert.AreEqual(20, ta.OnRemoved());
            ta.Tick(0.5f);
            Assert.AreEqual(30, ta.OnRemoved());
            ta.Tick(0.5f);
            Assert.AreEqual(30, ta.OnRemoved()); // capped at x3
            ta.OnBlocked();
            Assert.AreEqual(1, ta.Combo);
            Assert.AreEqual(60f - 1.5f - 3f, ta.TimeLeft, 0.01f);
            ta.OnBoardCleared();
            ta.OnBoardCleared();
            Assert.AreEqual(7, ta.NextBoardSize);
            Assert.IsTrue(SnakeBoard.Solvable(ta.NextBoard()));
            ta.Tick(100f);
            Assert.IsTrue(ta.Over);
            Assert.AreEqual(0, ta.OnRemoved());
            Assert.AreEqual(3, TimeAttackSession.GemsFor(250, 200));
            Assert.AreEqual(0, TimeAttackSession.GemsFor(150, 100));
        }

        [Test]
        public void SquareBoards_AreSolvableAtEverySize()
        {
            for (int n = 4; n <= SnakeGenerator.MaxSquare; n++)
                for (int seed = 0; seed < 5; seed++)
                {
                    SnakeLevel lv = SnakeGenerator.GenerateSquare(seed, n);
                    Assert.IsTrue(SnakeBoard.Solvable(lv), $"n={n} seed={seed}");
                    Assert.Greater(lv.Pieces.Count, 1);
                }
        }

        [Test]
        public void Achievements_PayGems()
        {
            var ach = new AchievementManager(_data, _rewards, _shop);
            _data.SuperExtremeLevelsCleared = 1;
            int gems = _data.Gems;
            var unlocked = ach.Evaluate();
            Assert.IsTrue(unlocked.Exists(a => a.Id == "super_extreme"));
            Assert.AreEqual(10, _data.Gems - gems);
            Assert.AreEqual(10, ach.LastGems);
            Assert.AreEqual(0, ach.Evaluate().Count);
        }

        [Test]
        public void CloudMerge_PicksTheProfileWithMoreProgress()
        {
            var local = new PlayerData { HighestUnlockedLevel = 30 };
            var cloud = new PlayerData { HighestUnlockedLevel = 45 };
            Assert.IsTrue(CloudSaveMerge.PreferCloud(local, cloud));
            Assert.IsFalse(CloudSaveMerge.PreferCloud(cloud, local));
            Assert.IsFalse(CloudSaveMerge.PreferCloud(local, null));
        }

        [Test]
        public void Save_RoundTripsTheNewFields()
        {
            var storage = new MemorySaveStorage();
            var sys = new SaveSystem(storage);
            _data.DailyChallengeStreak = 4; _data.BestDailyStreak = 6; _data.StreakFreezes = 1;
            _data.WeeklyEventWeek = 150; _data.WeeklyEventCleared = 3; _data.TimeAttackBest = 420;
            _data.InvWand = 3; _data.ArrowSkin = "jet"; _data.Settings.ColorblindMode = true; _data.Settings.IdleHints = false;
            _data.BossLevelsCleared = 2; _data.FlawlessClears = 7;
            Assert.IsTrue(sys.Save(_data));
            PlayerData back = sys.Load();
            Assert.AreEqual(4, back.DailyChallengeStreak);
            Assert.AreEqual(6, back.BestDailyStreak);
            Assert.AreEqual(1, back.StreakFreezes);
            Assert.AreEqual(150, back.WeeklyEventWeek);
            Assert.AreEqual(3, back.WeeklyEventCleared);
            Assert.AreEqual(420, back.TimeAttackBest);
            Assert.AreEqual(3, back.InvWand);
            Assert.AreEqual("jet", back.ArrowSkin);
            Assert.IsTrue(back.Settings.ColorblindMode);
            Assert.IsFalse(back.Settings.IdleHints);
            Assert.AreEqual(2, back.BossLevelsCleared);
            Assert.AreEqual(7, back.FlawlessClears);
            Assert.IsTrue(sys.TryImport(SaveSystem.Export(back), out PlayerData again));
            Assert.AreEqual(420, again.TimeAttackBest);
        }
            [Test]
        public void ShareCard_And_WinStreak()
        {
            string t = ShareCard.ForLevel("Daily #17", 2, 2, 3, 75f, 4);
            StringAssert.Contains("Daily #17", t);
            StringAssert.Contains("1m 15s", t);
            StringAssert.Contains("4 day streak", t);
            Assert.AreEqual(17, ShareCard.DailyNumber(new DateTime(2026, 12, 17)));
            StringAssert.Contains("320 points", ShareCard.ForTimeAttack(320, 4, true));
            Assert.AreEqual((0, 0, 0), WinStreakBonus.For(1));
            Assert.AreEqual((1, 0, 0), WinStreakBonus.For(2));
            Assert.AreEqual((1, 1, 1), WinStreakBonus.For(9));
        }
    }
}
