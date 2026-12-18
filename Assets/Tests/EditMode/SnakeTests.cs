using ArrowQuest.Data;
using ArrowQuest.Economy;
using ArrowQuest.Snake;
using NUnit.Framework;

namespace ArrowQuest.Tests
{
    public class SnakeTests
    {
        [Test]
        public void Generate_IsDeterministic()
        {
            SnakeLevel a = SnakeGenerator.Generate(57), b = SnakeGenerator.Generate(57);
            Assert.AreEqual(a.N, b.N);
            Assert.AreEqual(a.Pieces.Count, b.Pieces.Count);
            for (int i = 0; i < a.Pieces.Count; i++)
            {
                Assert.AreEqual(a.Pieces[i].Dir, b.Pieces[i].Dir);
                Assert.AreEqual(a.Pieces[i].Cells.Count, b.Pieces[i].Cells.Count);
            }
        }

        [Test]
        public void SampledLevels_AreSolvable_AndFillThePicture()
        {
            foreach (int level in new[] { 1, 2, 3, 10, 50, 100, 250, 500, 750, 999 })
            {
                SnakeLevel lv = SnakeGenerator.Generate(level);
                Assert.IsTrue(SnakeBoard.Solvable(lv), "Level " + level + " not solvable");
                var covered = new bool[lv.N, lv.N];
                foreach (SnakePiece p in lv.Pieces) foreach (var c in p.Cells) covered[c.r, c.c] = true;
                for (int r = 0; r < lv.N; r++)
                    for (int c = 0; c < lv.N; c++)
                        Assert.AreEqual(lv.Mask[r, c], covered[r, c], $"Level {level} cell {r},{c}");
            }
        }

        [Test]
        public void BoardSizes_GrowToFortyEight()
        {
            Assert.AreEqual(10, SnakeGenerator.Generate(1).N);
            Assert.AreEqual(48, SnakeConfig.For(999).N);
        }

        [Test]
        public void BlockedTap_CostsHeart_FreeTapRemoves()
        {
            var board = new SnakeBoard(SnakeGenerator.Generate(20));
            int hearts = board.Hearts;
            int blocked = 0;
            for (int r = 0; r < board.N && blocked == 0; r++)
                for (int c = 0; c < board.N && blocked == 0; c++)
                {
                    int id = board.IdAt(r, c);
                    if (id > 0 && !board.IsFree(id)) blocked = id;
                }
            Assert.Greater(blocked, 0);
            Assert.AreEqual(SnakeTapResult.Blocked, board.Tap(blocked, out var by));
            Assert.IsTrue(by.HasValue);
            Assert.AreEqual(hearts - 1, board.Hearts);
            Assert.IsTrue(board.IsLive(blocked));

            int free = board.FreeIds()[0];
            Assert.AreEqual(SnakeTapResult.Removed, board.Tap(free, out _));
            Assert.IsFalse(board.IsLive(free));
        }

        [Test]
        public void Eraser_RemovesBlockedArrowWithoutHeartLoss()
        {
            var board = new SnakeBoard(SnakeGenerator.Generate(30));
            int blocked = 0;
            foreach (SnakePiece p in board.Level.Pieces) if (!board.IsFree(p.Id)) { blocked = p.Id; break; }
            int hearts = board.Hearts;
            board.EraserArmed = true;
            Assert.AreEqual(SnakeTapResult.Erased, board.Tap(blocked, out _));
            Assert.AreEqual(hearts, board.Hearts);
            Assert.IsFalse(board.EraserArmed);
        }

        [Test]
        public void LosingAllHearts_Loses_AndStarsFollowHearts()
        {
            var board = new SnakeBoard(SnakeGenerator.Generate(40));
            Assert.AreEqual(3, board.Stars);
            while (!board.Lost)
            {
                int blocked = 0;
                foreach (SnakePiece p in board.Level.Pieces) if (board.IsLive(p.Id) && !board.IsFree(p.Id)) { blocked = p.Id; break; }
                Assert.Greater(blocked, 0);
                board.Tap(blocked, out _);
            }
            Assert.AreEqual(SnakeTapResult.Ignored, board.Tap(board.FreeIds()[0], out _));
            board.AddHeart();
            Assert.IsFalse(board.Lost);
        }

        [Test]
        public void Shop_PowerUpsThemesAndGems()
        {
            var data = new PlayerData { Coins = 100 };
            var coins = new CurrencyManager(data, new EconomyConfig());
            var shop = new ShopManager(data, coins);
            Assert.AreEqual(TransactionResult.Ok, shop.BuyPowerUp(PowerUp.Hint));
            Assert.AreEqual(70, data.Coins);
            Assert.AreEqual(1, shop.Owned(PowerUp.Hint));
            Assert.IsTrue(shop.ConsumeOwned(PowerUp.Hint));
            Assert.IsFalse(shop.ConsumeOwned(PowerUp.Hint));

            Assert.AreEqual(TransactionResult.InsufficientFunds, shop.BuyTheme("ocean"));
            Assert.AreEqual(8, shop.GrantLevelGems(10, 3));      // +1 three stars, +5 tenth level, +2 boss level
            Assert.AreEqual(0, shop.GrantLevelGems(10, 3));      // one-time
            data.Gems = 20;
            Assert.AreEqual(TransactionResult.Ok, shop.BuyTheme("ocean"));
            Assert.AreEqual("ocean", shop.CurrentTheme.Id);
            Assert.AreEqual(5, data.Gems);
            Assert.AreEqual(TransactionResult.AlreadyClaimed, shop.BuyTheme("ocean"));
            Assert.IsTrue(shop.UseTheme("classic"));
        }

        [Test]
        public void Save_RoundTripsShopFields()
        {
            var data = SaveSystem.CreateNew();
            data.Gems = 7; data.InvAuto = 2; data.ArrowTheme = "candy";
            var storage = new MemorySaveStorage();
            Assert.IsTrue(new SaveSystem(storage).Save(data));
            PlayerData back = new SaveSystem(storage).Load();
            Assert.AreEqual(7, back.Gems);
            Assert.AreEqual(2, back.InvAuto);
            Assert.AreEqual("candy", back.ArrowTheme);
        }
    }
}
