using System;
using ArrowQuest.Data;
using ArrowQuest.Economy;
using ArrowQuest.Snake;

namespace ArrowQuest.Progression
{
    /// <summary>
    /// Weekly event: every week (Monday to Sunday, local time) brings 5 themed levels, played in
    /// order. Each pays coins once; clearing all 5 pays gems and counts towards the
    /// "Weekly Champion" achievement. Same levels for every player in the same week.
    /// </summary>
    public sealed class WeeklyEventManager
    {
        public const int LevelsPerWeek = 5;
        public const int CoinsPerLevel = 60;
        public const int FinalGems = 10;
        /// <summary>Opens once this level is cleared.</summary>
        public const int UnlockLevel = 10;

        private static readonly DateTime Epoch = new DateTime(2024, 1, 1); // a Monday

        private readonly PlayerData _data;
        private readonly RewardManager _rewards;
        private readonly ShopManager _shop;
        private readonly IClock _clock;

        public WeeklyEventManager(PlayerData data, RewardManager rewards, ShopManager shop, IClock clock)
        {
            _data = data;
            _rewards = rewards;
            _shop = shop;
            _clock = clock;
        }

        public static int WeekIndexOf(DateTime date)
        {
            int days = (int)Math.Floor((date.Date - Epoch).TotalDays);
            return (int)Math.Floor(days / 7.0);
        }

        public int WeekIndex => WeekIndexOf(_clock.Now);

        public int DaysLeft
        {
            get
            {
                int days = (int)Math.Floor((_clock.Now.Date - Epoch).TotalDays);
                int dow = ((days % 7) + 7) % 7;
                return 7 - dow;
            }
        }

        public static bool IsUnlocked(int highestUnlockedLevel) => highestUnlockedLevel > UnlockLevel;

        /// <summary>Levels cleared this week (resets when a new week starts).</summary>
        public int Cleared
        {
            get
            {
                Refresh();
                return _data.WeeklyEventCleared;
            }
        }

        public bool AllCleared => Cleared >= LevelsPerWeek;

        private void Refresh()
        {
            int w = WeekIndex;
            if (_data.WeeklyEventWeek == w) return;
            _data.WeeklyEventWeek = w;
            _data.WeeklyEventCleared = 0;
        }

        /// <summary>Level number used to generate this week's board <paramref name="index"/> (0..4).</summary>
        public static int BoardLevel(int week, int index)
        {
            int span = 600;
            int v = ((week * 37 + index * 131) % span + span) % span;
            return 120 + v + index * 40; // 120..879
        }

        /// <summary>Boards 1-4 are Hard, the last one is the week's Boss.</summary>
        public static LevelTag BoardTag(int index) => index >= LevelsPerWeek - 1 ? LevelTag.Boss : LevelTag.Hard;

        public string ClaimKey(int index) => "weekly:" + WeekIndex + ":" + index;

        /// <summary>
        /// Records a cleared event level. Only the next level in order counts.
        /// Returns coins and gems paid (0 when replaying).
        /// </summary>
        public (int coins, int gems) Complete(int index)
        {
            Refresh();
            if (index != _data.WeeklyEventCleared || index >= LevelsPerWeek) return (0, 0);
            _data.WeeklyEventCleared++;
            int coins = _rewards.GrantWeekly(ClaimKey(index), CoinsPerLevel) == TransactionResult.Ok ? CoinsPerLevel : 0;
            int gems = 0;
            if (_data.WeeklyEventCleared >= LevelsPerWeek)
            {
                if (_shop.EarnGems(FinalGems, "weekly:" + WeekIndex + ":final") == TransactionResult.Ok)
                {
                    gems = FinalGems;
                    _data.WeeklyEventsCompleted++;
                }
            }
            return (coins, gems);
        }
    }
}
