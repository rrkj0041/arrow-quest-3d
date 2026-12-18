using System;
using System.Collections.Generic;

namespace ArrowQuest.Data
{
    /// <summary>
    /// Everything that is persisted for the player. Plain data; mutated only through the
    /// managers (CurrencyManager, ProgressManager, AchievementManager...) which enforce the rules.
    /// </summary>
    [Serializable]
    public sealed class PlayerData
    {
        public const int CurrentVersion = 1;
        public const int StartingCoins = 100;

        public int Version = CurrentVersion;
        public long Coins = StartingCoins;
        /// <summary>Premium currency (earned in play, never bought): hearts and arrow colour themes.</summary>
        public int Gems;
        /// <summary>Power-ups bought in the shop; they carry over between levels.</summary>
        public int InvHint, InvAuto, InvEraser;
        /// <summary>Magic Wand and Rotate boosters (new players start with one of each).</summary>
        public int InvWand = 1, InvRotate = 1;
        /// <summary>Daily-challenge streak freezes held (max 2).</summary>
        public int StreakFreezes;
        /// <summary>Arrow style in use (owned skins are claim keys "skin:&lt;id&gt;").</summary>
        public string ArrowSkin = "classic";
        /// <summary>Arrow colour theme in use (owned themes are claim keys "theme:&lt;id&gt;").</summary>
        public string ArrowTheme = "classic";

        // Progress
        /// <summary>Highest level the player may start (1-based, global numbering).</summary>
        public int HighestUnlockedLevel = 1;
        /// <summary>Highest world (0-based) the player may enter.</summary>
        public int HighestUnlockedWorld;
        /// <summary>World shown on the map when the game opens (0-based).</summary>
        public int CurrentWorld;
        /// <summary>Best star rating per completed level (level number -> 1..3).</summary>
        public Dictionary<int, int> LevelStars = new Dictionary<int, int>();
        /// <summary>One-time reward claim keys, e.g. "level:12:complete". Prevents duplicate claims.</summary>
        public HashSet<string> ClaimedRewards = new HashSet<string>();
        /// <summary>Unlocked achievement ids.</summary>
        public HashSet<string> Achievements = new HashSet<string>();

        public GameSettingsData Settings = new GameSettingsData();

        // Daily reward
        public string DailyRewardLastClaimDate = "";   // yyyy-MM-dd (local date)
        public int DailyRewardStreak;

        // Daily challenge
        public string DailyChallengeLastCompletedDate = "";
        public int DailyChallengesCompleted;
        /// <summary>Days in a row the daily challenge was finished (resets after a missed day).</summary>
        public int DailyChallengeStreak;
        public int BestDailyStreak;

        // Weekly event (5 themed levels a week)
        public int WeeklyEventWeek = -1;
        public int WeeklyEventCleared;
        public int WeeklyEventsCompleted;

        /// <summary>Levels won in a row (a lost level resets it). 2+ gives free boosters at the start.</summary>
        public int WinStreak;

        // Time Attack
        public int TimeAttackBest;
        public int TimeAttackPlays;

        // Special levels and clean play (achievements)
        public int BossLevelsCleared;
        public int ExtremeLevelsCleared;
        public int SuperExtremeLevelsCleared;
        /// <summary>Levels cleared with no mistakes and no power-ups.</summary>
        public int FlawlessClears;

        // Cloud save bookkeeping
        public long LastSavedUnixSeconds;

        // Tutorial
        public bool TutorialCompleted;
        /// <summary>Highest area whose "new area unlocked" popup was shown (one per 10 levels).</summary>
        public int CelebratedArea;

        // Ads bookkeeping (frequency caps survive restarts)
        public string RewardedAdsDate = "";
        public int RewardedAdsWatchedToday;
        public int LevelsSinceInterstitial;
        public long LastInterstitialUnixSeconds;

        // Stats
        public int TotalMoves;
        public int TotalLevelsCompleted;
        public int TotalArrowsCleared;
        public long FirstLaunchUnixSeconds;

        public int GetStars(int level) => LevelStars.TryGetValue(level, out int s) ? s : 0;
        public bool IsCompleted(int level) => LevelStars.ContainsKey(level);

        public int TotalStars
        {
            get
            {
                int sum = 0;
                foreach (int s in LevelStars.Values) sum += s;
                return sum;
            }
        }

        public int ThreeStarLevels
        {
            get
            {
                int n = 0;
                foreach (int s in LevelStars.Values) if (s >= 3) n++;
                return n;
            }
        }
    }
}
