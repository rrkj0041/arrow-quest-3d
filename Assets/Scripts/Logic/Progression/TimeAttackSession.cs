using System;
using ArrowQuest.Snake;

namespace ArrowQuest.Progression
{
    /// <summary>
    /// Time Attack rules (pure C#): 60 seconds, small boards one after another. Each arrow is
    /// worth 10 points times the combo (quick correct taps raise it to x2 and x3). A cleared
    /// board adds 5 seconds; a wrong tap costs 3 seconds and resets the combo (no hearts).
    /// Boards grow as more are cleared.
    /// </summary>
    public sealed class TimeAttackSession
    {
        public const float StartSeconds = 60f;
        public const float ClearBonusSeconds = 5f;
        public const float MistakePenaltySeconds = 3f;
        public const float ComboWindowSeconds = 1.5f;
        public const int PointsPerArrow = 10;
        public const int MaxCombo = 3;
        /// <summary>Time Attack opens once this level is cleared.</summary>
        public const int UnlockLevel = 20;

        private float _clock;
        private float _lastHit = -99f;

        public readonly int Seed;
        public float TimeLeft { get; private set; } = StartSeconds;
        public int Score { get; private set; }
        public int Combo { get; private set; } = 1;
        public int BoardsCleared { get; private set; }
        public int ArrowsCleared { get; private set; }
        public int Mistakes { get; private set; }
        public bool Over { get; private set; }

        /// <summary>Path stop this run plays (0 = free run).</summary>
        public readonly int Stop;

        public TimeAttackSession(int seed, int stop = 0) { Seed = seed; Stop = stop; }

        public static bool IsUnlocked(int highestUnlockedLevel) => highestUnlockedLevel > UnlockLevel;

        /// <summary>Board size for the next board: 6x6 growing to 12x12.</summary>
        public int NextBoardSize => Stop > 0 ? Math.Min(10, TimeAttackPath.StartBoardSize(Stop) + BoardsCleared / 3) : Math.Min(SnakeGenerator.MaxSquare, 6 + BoardsCleared / 2);

        public SnakeLevel NextBoard() => SnakeGenerator.GenerateSquare(Seed * 31 + BoardsCleared * 7919 + 1, NextBoardSize);

        public void Tick(float dt)
        {
            if (Over || dt <= 0f) return;
            _clock += dt;
            TimeLeft -= dt;
            if (TimeLeft <= 0f) { TimeLeft = 0f; Over = true; }
        }

        /// <summary>A correct tap. Returns the points scored.</summary>
        public int OnRemoved()
        {
            if (Over) return 0;
            Combo = _clock - _lastHit <= ComboWindowSeconds ? Math.Min(MaxCombo, Combo + 1) : 1;
            _lastHit = _clock;
            int pts = PointsPerArrow * Combo;
            Score += pts;
            ArrowsCleared++;
            return pts;
        }

        public void OnBlocked()
        {
            if (Over) return;
            Combo = 1;
            _lastHit = -99f;
            Mistakes++;
            TimeLeft = Math.Max(0f, TimeLeft - MistakePenaltySeconds);
            if (TimeLeft <= 0f) Over = true;
        }

        public void OnBoardCleared()
        {
            if (Over) return;
            BoardsCleared++;
            TimeLeft += ClearBonusSeconds;
        }

        /// <summary>Ends the run early (player quit).</summary>
        public void End() => Over = true;

        public static int CoinsFor(int score) => Math.Min(300, Math.Max(0, score) / 10);

        /// <summary>Gems for beating the previous best (only once the score is worth it).</summary>
        public static int GemsFor(int score, int previousBest) => score > previousBest && score >= 200 ? 3 : 0;
    }

    /// <summary>Win-streak bonus: free boosters at the start of a level after winning in a row.</summary>
    public static class WinStreakBonus
    {
        /// <summary>Free (hints, autos, erasers) for a streak: 2+ wins: a Hint, 4+: also an Auto, 6+: also an Eraser.</summary>
        public static (int hints, int autos, int erasers) For(int streak) =>
            (streak >= 2 ? 1 : 0, streak >= 4 ? 1 : 0, streak >= 6 ? 1 : 0);
    }
}
