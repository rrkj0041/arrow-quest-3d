using System;
using System.Collections.Generic;

namespace ArrowQuest.Progression
{
    public struct LeaderboardEntry
    {
        public int Rank;
        public string PlayerName;
        public long Score;
        public bool IsLocalPlayer;
    }

    /// <summary>
    /// Provider abstraction for a future online leaderboard (Google Play Games, a web
    /// platform SDK, a custom backend...). The game only talks to this interface.
    /// </summary>
    public interface ILeaderboardProvider
    {
        string Name { get; }
        /// <summary>False until a real online service is configured.</summary>
        bool IsOnline { get; }
        void SubmitScore(string boardId, long score, Action<bool> onDone);
        void FetchTop(string boardId, int count, Action<bool, IReadOnlyList<LeaderboardEntry>> onDone);
    }

    /// <summary>
    /// Default provider: no online service. It never invents other players' scores; it only
    /// reports that the leaderboard is offline so the UI can show the player's own stats.
    /// </summary>
    public sealed class OfflineLeaderboardProvider : ILeaderboardProvider
    {
        public const string TotalStarsBoard = "total_stars";

        public string Name => "Offline (not configured)";
        public bool IsOnline => false;

        public void SubmitScore(string boardId, long score, Action<bool> onDone) => onDone?.Invoke(false);

        public void FetchTop(string boardId, int count, Action<bool, IReadOnlyList<LeaderboardEntry>> onDone) =>
            onDone?.Invoke(false, Array.Empty<LeaderboardEntry>());
    }
}
