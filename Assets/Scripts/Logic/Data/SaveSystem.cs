using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using ArrowQuest.Util;

namespace ArrowQuest.Data
{
    /// <summary>Where save files physically live. Unity uses files under persistentDataPath.</summary>
    public interface ISaveStorage
    {
        bool TryRead(string name, out string content);
        /// <summary>Must be atomic (write temp + replace) so a crash never leaves a half file.</summary>
        void Write(string name, string content);
        void Delete(string name);
    }

    /// <summary>In-memory storage for tests and editor tooling.</summary>
    public sealed class MemorySaveStorage : ISaveStorage
    {
        public readonly Dictionary<string, string> Files = new Dictionary<string, string>();
        public bool TryRead(string name, out string content) => Files.TryGetValue(name, out content);
        public void Write(string name, string content) => Files[name] = content;
        public void Delete(string name) => Files.Remove(name);
    }

    public enum LoadSource
    {
        Primary,
        Backup,
        NewPlayer
    }

    /// <summary>
    /// Versioned, checksummed JSON save system.
    ///  - Every save keeps the previous good file as a backup.
    ///  - Loading verifies the checksum; a corrupt or edited primary falls back to the backup,
    ///    then to a fresh profile. It never throws to the caller.
    ///  - Older versions are migrated forward; values are sanitized on load.
    /// </summary>
    public sealed class SaveSystem
    {
        public const string PrimaryFile = "arrowquest_save.json";
        public const string BackupFile = "arrowquest_save.bak.json";
        public const long MaxCoins = 999_999_999;
        private const string Salt = "ArrowQuest3D::save::v1";

        private readonly ISaveStorage _storage;

        public LoadSource LastLoadSource { get; private set; }
        public string LastError { get; private set; }

        public SaveSystem(ISaveStorage storage)
        {
            _storage = storage ?? throw new ArgumentNullException(nameof(storage));
        }

        // ------------------------------------------------------------------ Save
        public bool Save(PlayerData data)
        {
            try
            {
                data.LastSavedUnixSeconds = DateKeys.ToUnixSeconds(DateTime.Now);
                string json = Export(data);

                // Rotate: current primary (if valid) becomes the backup.
                if (_storage.TryRead(PrimaryFile, out string existing) && TryDecode(existing, out _))
                    _storage.Write(BackupFile, existing);
                _storage.Write(PrimaryFile, json);
                LastError = null;
                return true;
            }
            catch (Exception e)
            {
                LastError = e.Message;
                return false;
            }
        }

        // ------------------------------------------------------------------ Load
        public PlayerData Load()
        {
            if (_storage.TryRead(PrimaryFile, out string primary) && TryDecode(primary, out PlayerData p))
            {
                LastLoadSource = LoadSource.Primary;
                return p;
            }
            if (_storage.TryRead(BackupFile, out string backup) && TryDecode(backup, out PlayerData b))
            {
                LastLoadSource = LoadSource.Backup;
                LastError = "Primary save was missing or corrupt; restored backup";
                return b;
            }
            LastLoadSource = LoadSource.NewPlayer;
            return CreateNew();
        }

        /// <summary>Kept in sync with WeeklyEventManager.LevelsPerWeek (Data cannot reference Progression).</summary>
        private const int WeeklyEventLevels = 5;

        /// <summary>The checksummed save text for a profile (cloud upload).</summary>
        public static string Export(PlayerData data)
        {
            string payload = MiniJson.Serialize(ToDictionary(data));
            return MiniJson.Serialize(new Dictionary<string, object>
            {
                { "version", PlayerData.CurrentVersion },
                { "checksum", Checksum(payload) },
                { "payload", payload }
            });
        }

        /// <summary>Reads text made by <see cref="Export"/>; false if it is damaged or from a newer version.</summary>
        public bool TryImport(string json, out PlayerData data) => TryDecode(json, out data);

        public static PlayerData CreateNew()
        {
            return new PlayerData { FirstLaunchUnixSeconds = DateKeys.ToUnixSeconds(DateTime.Now) };
        }

        public void DeleteAll()
        {
            _storage.Delete(PrimaryFile);
            _storage.Delete(BackupFile);
        }

        private bool TryDecode(string json, out PlayerData data)
        {
            data = null;
            try
            {
                if (!(MiniJson.Deserialize(json) is IDictionary<string, object> envelope)) return false;
                string payload = MiniJson.GetString(envelope, "payload", null);
                string checksum = MiniJson.GetString(envelope, "checksum", null);
                int version = MiniJson.GetInt(envelope, "version", 0);
                if (payload == null || checksum == null || version <= 0) return false;
                if (!string.Equals(checksum, Checksum(payload), StringComparison.Ordinal))
                {
                    LastError = "Checksum mismatch";
                    return false;
                }
                if (version > PlayerData.CurrentVersion)
                {
                    LastError = "Save is from a newer game version";
                    return false;
                }
                if (!(MiniJson.Deserialize(payload) is IDictionary<string, object> dict)) return false;
                if (version < PlayerData.CurrentVersion) Migrate(dict, version);
                data = FromDictionary(dict);
                Sanitize(data);
                return true;
            }
            catch (Exception e)
            {
                LastError = e.Message;
                return false;
            }
        }

        // ------------------------------------------------------------------ Migration
        /// <summary>
        /// Upgrades older payloads one version at a time. Version 1 is the first release, so
        /// there is nothing to migrate yet; append "if (v == 1) { ...; v = 2; }" steps here.
        /// </summary>
        private static void Migrate(IDictionary<string, object> d, int fromVersion)
        {
            int v = fromVersion;
            if (v < 1) d.Clear();
        }

        private static void Sanitize(PlayerData d)
        {
            if (d.Coins < 0) d.Coins = 0;
            if (d.Coins > MaxCoins) d.Coins = MaxCoins;
            if (d.HighestUnlockedLevel < 1) d.HighestUnlockedLevel = 1;
            if (d.HighestUnlockedWorld < 0) d.HighestUnlockedWorld = 0;
            if (d.CurrentWorld < 0 || d.CurrentWorld > d.HighestUnlockedWorld) d.CurrentWorld = d.HighestUnlockedWorld;
            if (d.TotalArrowsCleared < 0) d.TotalArrowsCleared = 0;
            var fixedStars = new Dictionary<int, int>();
            foreach (KeyValuePair<int, int> kv in d.LevelStars)
            {
                if (kv.Key < 1) continue;
                fixedStars[kv.Key] = Math.Max(1, Math.Min(3, kv.Value));
            }
            d.LevelStars = fixedStars;
            if (d.DailyRewardStreak < 0) d.DailyRewardStreak = 0;
            if (d.DailyChallengeStreak < 0) d.DailyChallengeStreak = 0;
            if (d.BestDailyStreak < d.DailyChallengeStreak) d.BestDailyStreak = d.DailyChallengeStreak;
            if (d.WeeklyEventCleared < 0 || d.WeeklyEventCleared > WeeklyEventLevels) d.WeeklyEventCleared = 0;
            if (d.TimeAttackBest < 0) d.TimeAttackBest = 0;
            if (d.WinStreak < 0) d.WinStreak = 0;
            if (d.Gems < 0) d.Gems = 0;
            if (d.InvWand < 0) d.InvWand = 0;
            if (d.InvRotate < 0) d.InvRotate = 0;
            if (d.StreakFreezes < 0) d.StreakFreezes = 0;
            if (d.StreakFreezes > 2) d.StreakFreezes = 2;
            if (string.IsNullOrEmpty(d.ArrowSkin)) d.ArrowSkin = "classic";
            if (d.Settings == null) d.Settings = new GameSettingsData();
            d.Settings.MusicVolume = Clamp01(d.Settings.MusicVolume);
            d.Settings.SfxVolume = Clamp01(d.Settings.SfxVolume);
            if (string.IsNullOrEmpty(d.Settings.Language)) d.Settings.Language = "en";
            d.Version = PlayerData.CurrentVersion;
        }

        private static float Clamp01(float v) => v < 0f ? 0f : (v > 1f ? 1f : v);

        public static string Checksum(string payload)
        {
            unchecked
            {
                ulong hash = 14695981039346656037UL;
                foreach (char c in Salt + payload)
                {
                    hash ^= c;
                    hash *= 1099511628211UL;
                }
                return hash.ToString("x16", CultureInfo.InvariantCulture);
            }
        }

        // ------------------------------------------------------------------ Mapping
        private static Dictionary<string, object> ToDictionary(PlayerData d)
        {
            var stars = new Dictionary<string, object>();
            foreach (KeyValuePair<int, int> kv in d.LevelStars)
                stars[kv.Key.ToString(CultureInfo.InvariantCulture)] = kv.Value;

            var claimed = new List<object>();
            foreach (string c in d.ClaimedRewards) claimed.Add(c);
            claimed.Sort((a, b) => string.CompareOrdinal((string)a, (string)b));

            var achievements = new List<object>();
            foreach (string a in d.Achievements) achievements.Add(a);
            achievements.Sort((a, b) => string.CompareOrdinal((string)a, (string)b));

            return new Dictionary<string, object>
            {
                { "coins", d.Coins },
                { "gems", d.Gems },
                { "invHint", d.InvHint },
                { "invAuto", d.InvAuto },
                { "invEraser", d.InvEraser },
                { "invWand", d.InvWand },
                { "invRotate", d.InvRotate },
                { "streakFreezes", d.StreakFreezes },
                { "arrowSkin", d.ArrowSkin ?? "classic" },
                { "arrowTheme", d.ArrowTheme ?? "classic" },
                { "highestUnlocked", d.HighestUnlockedLevel },
                { "highestWorld", d.HighestUnlockedWorld },
                { "currentWorld", d.CurrentWorld },
                { "achievements", achievements },
                { "stars", stars },
                { "claimed", claimed },
                { "settings", new Dictionary<string, object>
                    {
                        { "music", d.Settings.MusicOn },
                        { "sound", d.Settings.SoundOn },
                        { "vibration", d.Settings.VibrationOn },
                        { "language", d.Settings.Language },
                        { "musicVolume", (double)d.Settings.MusicVolume },
                        { "sfxVolume", (double)d.Settings.SfxVolume },
                        { "colorblind", d.Settings.ColorblindMode },
                        { "idleHints", d.Settings.IdleHints },
                        { "cloudSave", d.Settings.CloudSave }
                    }
                },
                { "dailyLast", d.DailyRewardLastClaimDate ?? "" },
                { "dailyStreak", d.DailyRewardStreak },
                { "challengeLast", d.DailyChallengeLastCompletedDate ?? "" },
                { "challengeCount", d.DailyChallengesCompleted },
                { "challengeStreak", d.DailyChallengeStreak },
                { "bestChallengeStreak", d.BestDailyStreak },
                { "weeklyWeek", d.WeeklyEventWeek },
                { "weeklyCleared", d.WeeklyEventCleared },
                { "weeklyDone", d.WeeklyEventsCompleted },
                { "timeAttackBest", d.TimeAttackBest },
                { "winStreak", d.WinStreak },
                { "timeAttackPlays", d.TimeAttackPlays },
                { "bossCleared", d.BossLevelsCleared },
                { "extremeCleared", d.ExtremeLevelsCleared },
                { "superExtremeCleared", d.SuperExtremeLevelsCleared },
                { "flawless", d.FlawlessClears },
                { "savedAt", d.LastSavedUnixSeconds },
                { "tutorialDone", d.TutorialCompleted },
                { "celebratedArea", d.CelebratedArea },
                { "adsDate", d.RewardedAdsDate ?? "" },
                { "adsToday", d.RewardedAdsWatchedToday },
                { "levelsSinceInterstitial", d.LevelsSinceInterstitial },
                { "lastInterstitial", d.LastInterstitialUnixSeconds },
                { "totalMoves", d.TotalMoves },
                { "totalCompleted", d.TotalLevelsCompleted },
                { "totalArrows", d.TotalArrowsCleared },
                { "firstLaunch", d.FirstLaunchUnixSeconds }
            };
        }

        private static PlayerData FromDictionary(IDictionary<string, object> d)
        {
            var p = new PlayerData
            {
                Coins = MiniJson.GetLong(d, "coins", PlayerData.StartingCoins),
                Gems = MiniJson.GetInt(d, "gems", 0),
                InvHint = MiniJson.GetInt(d, "invHint", 0),
                InvAuto = MiniJson.GetInt(d, "invAuto", 0),
                InvEraser = MiniJson.GetInt(d, "invEraser", 0),
                InvWand = MiniJson.GetInt(d, "invWand", 1),
                InvRotate = MiniJson.GetInt(d, "invRotate", 1),
                StreakFreezes = MiniJson.GetInt(d, "streakFreezes", 0),
                ArrowSkin = MiniJson.GetString(d, "arrowSkin", "classic"),
                ArrowTheme = MiniJson.GetString(d, "arrowTheme", "classic"),
                HighestUnlockedLevel = MiniJson.GetInt(d, "highestUnlocked", 1),
                HighestUnlockedWorld = MiniJson.GetInt(d, "highestWorld", 0),
                CurrentWorld = MiniJson.GetInt(d, "currentWorld", 0),
                DailyChallengesCompleted = MiniJson.GetInt(d, "challengeCount", 0),
                DailyChallengeStreak = MiniJson.GetInt(d, "challengeStreak", 0),
                BestDailyStreak = MiniJson.GetInt(d, "bestChallengeStreak", 0),
                WeeklyEventWeek = MiniJson.GetInt(d, "weeklyWeek", -1),
                WeeklyEventCleared = MiniJson.GetInt(d, "weeklyCleared", 0),
                WeeklyEventsCompleted = MiniJson.GetInt(d, "weeklyDone", 0),
                TimeAttackBest = MiniJson.GetInt(d, "timeAttackBest", 0),
                WinStreak = MiniJson.GetInt(d, "winStreak", 0),
                TimeAttackPlays = MiniJson.GetInt(d, "timeAttackPlays", 0),
                BossLevelsCleared = MiniJson.GetInt(d, "bossCleared", 0),
                ExtremeLevelsCleared = MiniJson.GetInt(d, "extremeCleared", 0),
                SuperExtremeLevelsCleared = MiniJson.GetInt(d, "superExtremeCleared", 0),
                FlawlessClears = MiniJson.GetInt(d, "flawless", 0),
                LastSavedUnixSeconds = MiniJson.GetLong(d, "savedAt", 0),
                TotalArrowsCleared = MiniJson.GetInt(d, "totalArrows", 0),
                DailyRewardLastClaimDate = MiniJson.GetString(d, "dailyLast", ""),
                DailyRewardStreak = MiniJson.GetInt(d, "dailyStreak", 0),
                DailyChallengeLastCompletedDate = MiniJson.GetString(d, "challengeLast", ""),
                TutorialCompleted = MiniJson.GetBool(d, "tutorialDone", false),
                CelebratedArea = MiniJson.GetInt(d, "celebratedArea", 0),
                RewardedAdsDate = MiniJson.GetString(d, "adsDate", ""),
                RewardedAdsWatchedToday = MiniJson.GetInt(d, "adsToday", 0),
                LevelsSinceInterstitial = MiniJson.GetInt(d, "levelsSinceInterstitial", 0),
                LastInterstitialUnixSeconds = MiniJson.GetLong(d, "lastInterstitial", 0),
                TotalMoves = MiniJson.GetInt(d, "totalMoves", 0),
                TotalLevelsCompleted = MiniJson.GetInt(d, "totalCompleted", 0),
                FirstLaunchUnixSeconds = MiniJson.GetLong(d, "firstLaunch", 0)
            };

            IDictionary<string, object> stars = MiniJson.GetObject(d, "stars");
            if (stars != null)
            {
                foreach (KeyValuePair<string, object> kv in stars)
                {
                    if (int.TryParse(kv.Key, NumberStyles.Integer, CultureInfo.InvariantCulture, out int level))
                        p.LevelStars[level] = MiniJson.GetInt(stars, kv.Key, 1);
                }
            }

            IList<object> claimed = MiniJson.GetArray(d, "claimed");
            if (claimed != null)
                foreach (object c in claimed)
                    if (c is string s) p.ClaimedRewards.Add(s);

            IList<object> ach = MiniJson.GetArray(d, "achievements");
            if (ach != null)
                foreach (object a in ach)
                    if (a is string s) p.Achievements.Add(s);

            IDictionary<string, object> s2 = MiniJson.GetObject(d, "settings");
            if (s2 != null)
            {
                p.Settings.MusicOn = MiniJson.GetBool(s2, "music", true);
                p.Settings.SoundOn = MiniJson.GetBool(s2, "sound", true);
                p.Settings.VibrationOn = MiniJson.GetBool(s2, "vibration", true);
                p.Settings.Language = MiniJson.GetString(s2, "language", "en");
                p.Settings.MusicVolume = (float)GetDouble(s2, "musicVolume", 0.6);
                p.Settings.SfxVolume = (float)GetDouble(s2, "sfxVolume", 0.9);
                p.Settings.ColorblindMode = MiniJson.GetBool(s2, "colorblind", false);
                p.Settings.IdleHints = MiniJson.GetBool(s2, "idleHints", true);
                p.Settings.CloudSave = MiniJson.GetBool(s2, "cloudSave", false);
            }
            return p;
        }

        private static double GetDouble(IDictionary<string, object> d, string key, double fallback)
        {
            if (!d.TryGetValue(key, out object v) || v == null) return fallback;
            if (v is double db) return db;
            if (v is long l) return l;
            return fallback;
        }

        /// <summary>Debug helper: human readable dump of a save.</summary>
        public static string Describe(PlayerData d)
        {
            var sb = new StringBuilder();
            sb.Append("coins=").Append(d.Coins)
              .Append(" unlocked=").Append(d.HighestUnlockedLevel)
              .Append(" completed=").Append(d.LevelStars.Count)
              .Append(" stars=").Append(d.TotalStars);
            return sb.ToString();
        }
    }
}
