namespace ArrowQuest.Data
{
    /// <summary>
    /// Decides which profile wins when the phone's save and the cloud save differ (new phone,
    /// reinstall, two devices). The one with more progress wins: furthest level, then stars,
    /// then arrows cleared, then the newer save. Never mixes the two, so coins cannot be duplicated.
    /// </summary>
    public static class CloudSaveMerge
    {
        public static bool PreferCloud(PlayerData local, PlayerData cloud)
        {
            if (cloud == null) return false;
            if (local == null) return true;
            if (cloud.HighestUnlockedLevel != local.HighestUnlockedLevel) return cloud.HighestUnlockedLevel > local.HighestUnlockedLevel;
            if (cloud.TotalStars != local.TotalStars) return cloud.TotalStars > local.TotalStars;
            if (cloud.TotalArrowsCleared != local.TotalArrowsCleared) return cloud.TotalArrowsCleared > local.TotalArrowsCleared;
            return cloud.LastSavedUnixSeconds > local.LastSavedUnixSeconds;
        }
    }
}
