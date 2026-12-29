using System;

namespace ArrowQuest.Progression
{
    /// <summary>
    /// The Time Attack path (pure C#): numbered stops, open from the start. Every stop is a normal
    /// Time Attack run (boards keep coming while the timer runs); it is passed by clearing a target
    /// number of boards before time is up, and more boards earn 2 and 3 stars. All numbers are
    /// constants here so they are easy to tune.
    /// </summary>
    public static class TimeAttackPath
    {
        /// <summary>A chest sits on the path after every 5th stop; every second chest is the big one.</summary>
        public const int ChestEvery = 5;

        public const int BaseCoins = 80, CoinsPerStop = 4, MaxStopCoins = 200;
        public const int StarBonusCoins = 20;
        public const int SmallChestCoins = 400, SmallChestGems = 2;
        public const int BigChestCoins = 1200, BigChestGems = 5, BigChestHints = 1;

        /// <summary>Boards to clear to pass a stop: 2 at the start, growing slowly (1 more every 2 stops, at most 9).</summary>
        public static int TargetBoards(int stop) => Math.Min(9, 2 + (Math.Max(1, stop) - 1) / 2);

        /// <summary>Boards needed for 2 and 3 stars.</summary>
        public static int BoardsForStars(int stop, int stars) => TargetBoards(stop) + (stars >= 3 ? 4 : stars == 2 ? 2 : 0);

        public static int StarsFor(int stop, int boardsCleared)
        {
            if (boardsCleared >= BoardsForStars(stop, 3)) return 3;
            if (boardsCleared >= BoardsForStars(stop, 2)) return 2;
            return boardsCleared >= TargetBoards(stop) ? 1 : 0;
        }

        /// <summary>First board is 5x5 to 8x8 depending on the stop (boards also grow a little during a run).</summary>
        public static int StartBoardSize(int stop) => Math.Min(8, 5 + (Math.Max(1, stop) - 1) / 6);

        /// <summary>Coins for passing a stop with this many stars (paid in full on every replay).</summary>
        public static int CoinsFor(int stop, int stars) =>
            stars <= 0 ? 0 : Math.Min(MaxStopCoins, BaseCoins + CoinsPerStop * (Math.Max(1, stop) - 1)) + StarBonusCoins * (stars - 1);

        // ---- chests: chest k (1, 2, ...) opens once stop k * ChestEvery is passed.
        public static bool IsBigChest(int chest) => chest % 2 == 0;
        public static int ChestCoins(int chest) => IsBigChest(chest) ? BigChestCoins : SmallChestCoins;
        public static int ChestGems(int chest) => IsBigChest(chest) ? BigChestGems : SmallChestGems;
        public static string ChestKey(int chest) => "tachest_" + chest;

        // ---- stars per stop are kept in the saved claim keys ("tastar_{stop}_{stars}"), best one wins.
        public static string StarKey(int stop, int stars) => "tastar_" + stop + "_" + stars;
    }
}
