using System;
using System.Text;

namespace ArrowQuest.Progression
{
    /// <summary>
    /// Short spoiler-free result text for WhatsApp / Instagram, in the style of word-game share
    /// cards: which puzzle, hearts kept as coloured hearts, stars, time and streak.
    /// </summary>
    public static class ShareCard
    {
        public const string GameName = "Slinqo 3D";
        public const string StoreUrl = "https://play.google.com/store/apps/details?id=com.slinqo.game";
        private static readonly DateTime DailyEpoch = new DateTime(2026, 12, 1);

        /// <summary>Daily puzzle number (#1 = 1 Dec 2026).</summary>
        public static int DailyNumber(DateTime date) => Math.Max(1, (int)(date.Date - DailyEpoch).TotalDays + 1);

        public static string Hearts(int kept, int max)
        {
            var sb = new StringBuilder();
            for (int i = 0; i < Math.Max(kept, max); i++) sb.Append(i < kept ? "\u2764\uFE0F" : "\U0001F5A4"); // red / black heart
            return sb.ToString();
        }

        public static string Stars(int stars)
        {
            var sb = new StringBuilder();
            for (int i = 0; i < 3; i++) sb.Append(i < stars ? "\u2B50" : "\u2606");
            return sb.ToString();
        }

        public static string Time(float seconds)
        {
            int s = Math.Max(0, (int)Math.Round(seconds));
            return s >= 60 ? $"{s / 60}m {s % 60:00}s" : $"{s}s";
        }

        /// <param name="title">e.g. "Daily #17", "Level 42 (Boss)", "Weekly 3/5".</param>
        public static string ForLevel(string title, int stars, int heartsKept, int maxHearts, float seconds, int streak, string streakLabel = "day streak")
        {
            var sb = new StringBuilder();
            sb.Append(GameName).Append(" \u2022 ").Append(title).Append('\n');
            sb.Append(Stars(stars)).Append('\n');
            sb.Append(Hearts(heartsKept, maxHearts)).Append("  \u23F1 ").Append(Time(seconds)).Append('\n');
            if (streak >= 2) sb.Append("\U0001F525 ").Append(streak).Append(' ').Append(streakLabel).Append('\n');
            sb.Append("Can you beat it? ").Append(StoreUrl);
            return sb.ToString();
        }

        public static string ForTimeAttack(int score, int boards, bool newBest)
        {
            var sb = new StringBuilder();
            sb.Append(GameName).Append(" \u2022 Time Attack\n");
            sb.Append("\u26A1 ").Append(score).Append(" points, ").Append(boards).Append(boards == 1 ? " board" : " boards").Append(" in 60s");
            if (newBest) sb.Append(" (new best!)");
            sb.Append('\n').Append("Can you beat it? ").Append(StoreUrl);
            return sb.ToString();
        }
    }
}
