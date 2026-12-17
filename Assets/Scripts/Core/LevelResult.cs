using ArrowQuest.Economy;
using ArrowQuest.Progression;

namespace ArrowQuest.Core
{
    /// <summary>Everything the victory screen needs to present a finished level.</summary>
    public struct LevelResult
    {
        public int Level;              // 0 for the daily challenge
        public bool IsDaily;
        public int Stars;
        public int Moves;
        public int Mistakes;
        public int Gems;
        public string PictureName;
        public float Efficiency;
        public RewardBreakdown Reward;
        public int DailyCoins;
        public int AchievementCoins;
        public CompletionResult Completion;
        public string[] NewAchievements;
        public bool HasNextLevel;
    }
}
