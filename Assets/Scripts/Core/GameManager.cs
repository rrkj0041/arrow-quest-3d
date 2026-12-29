using System;
using System.Collections;
using System.Collections.Generic;
using ArrowQuest.Audio;
using ArrowQuest.Controls;
using ArrowQuest.Data;
using ArrowQuest.Economy;
using ArrowQuest.Gameplay;
using ArrowQuest.Monetization;
using ArrowQuest.Progression;
using ArrowQuest.Puzzle;
using ArrowQuest.Snake;
using ArrowQuest.UI;
using ArrowQuest.Visuals;
using UnityEngine;

namespace ArrowQuest.Core
{
    /// <summary>
    /// Game flow coordinator: menus, world map, starting/finishing levels, rewards, pause,
    /// tutorial and daily features. Systems are created by <see cref="GameBootstrapper"/> and
    /// passed in explicitly (no global singletons).
    /// </summary>
    public sealed class GameManager : MonoBehaviour
    {
        public sealed class Services
        {
            public GameConfig Config;
            public SaveService Save;
            public IClock Clock;
            public LevelRepository Levels;
            public WorldData[] Worlds;
            public AudioManager Audio;
            public AdsManager Ads;
            public PuzzleManager Puzzle;
            public InputManager Input;
            public CameraRig Rig;
            public EnvironmentBuilder Environment;
            public WorldMapView Map;
            public EffectsManager Effects;
            public UIManager UI;
            public ILeaderboardProvider Leaderboard;
        }

        private Services _s;
        private readonly Dictionary<int, Transform> _gameplayScenery = new Dictionary<int, Transform>();
        private int _atmosphereWorld = -1;

        public GameStateManager State { get; } = new GameStateManager();
        public GameConfig Config => _s.Config;
        public PlayerData Data => _s.Save.Data;
        public IClock Clock => _s.Clock;
        public CurrencyManager Currency { get; private set; }
        public ShopManager Shop { get; private set; }
        public RewardManager Rewards { get; private set; }
        public ProgressManager Progress { get; private set; }
        public DailyRewardManager DailyReward { get; private set; }
        public DailyChallengeManager DailyChallenge { get; private set; }
        public WeeklyEventManager Weekly { get; private set; }
        public CloudSaveService Cloud { get; private set; }
        public AchievementManager Achievements { get; private set; }
        public LevelRepository Levels => _s.Levels;
        public WorldData[] Worlds => _s.Worlds;
        public AudioManager Audio => _s.Audio;
        public AdsManager Ads => _s.Ads;
        public PuzzleManager Puzzle => _s.Puzzle;
        public UIManager UI => _s.UI;
        public ILeaderboardProvider Leaderboard => _s.Leaderboard;
        public WorldMapView Map => _s.Map;
        public InputManager Input => _s.Input;
        public CameraRig Rig => _s.Rig;

        public enum PlayMode { Level, Daily, Weekly, TimeAttack }

        public LevelDefinition CurrentLevel { get; private set; }
        public PlayMode Mode { get; private set; }
        public bool IsDailyChallenge => Mode == PlayMode.Daily;
        public bool IsWeekly => Mode == PlayMode.Weekly;
        public bool IsTimeAttack => Mode == PlayMode.TimeAttack;
        /// <summary>Weekly event level being played (0..4).</summary>
        public int WeeklyIndex { get; private set; }
        /// <summary>Running Time Attack, or null.</summary>
        public TimeAttackSession TimeAttack { get; private set; }
        /// <summary>Special-level tag of the board being played.</summary>
        public LevelTag CurrentTag { get; private set; }
        /// <summary>Text of the last result, ready to share.</summary>
        public string LastShareText { get; private set; }
        private float _levelStart;
        public int CurrentWorld => Mathf.Clamp(Data.CurrentWorld, 0, LevelCatalog.WorldCount - 1);
        public LevelResult LastResult { get; private set; }
        public bool TutorialActive { get; set; }

        /// <summary>Map stage (10-level area inside the current world) shown on the level-select map.</summary>
        public int CurrentStage { get; private set; }
        /// <summary>Environment of a 0-based area (a new one every 10 levels).</summary>
        public WorldData AreaTheme(int area) => EnvironmentCatalog.Get(area, Worlds);
        public int CurrentArea => LevelCatalog.AreaIndex(CurrentWorld, CurrentStage);

        public event Action<long> CoinsChanged;

        public void Initialize(Services services)
        {
            _s = services;
            EconomyConfig eco = services.Config.Economy;
            Currency = new CurrencyManager(Data, eco);
            Shop = new ShopManager(Data, Currency);
            Shop.Changed += services.Save.MarkDirty;
            Shop.Changed += () => { if (State.Current == GameState.Playing) UI.Gameplay.Refresh(); };
            Rewards = new RewardManager(Currency, eco);
            Progress = new ProgressManager(Data, services.Levels.Count);
            DailyReward = new DailyRewardManager(Data, Currency, eco, services.Clock);
            DailyChallenge = new DailyChallengeManager(Data, Rewards, services.Clock, Shop);
            Weekly = new WeeklyEventManager(Data, Rewards, Shop, services.Clock);
            Achievements = new AchievementManager(Data, Rewards, Shop);
            Cloud = gameObject.AddComponent<CloudSaveService>();
            Cloud.Initialize(services.Save, this);

            Currency.Changed += services.Save.MarkDirty;
            Currency.BalanceChanged += (o, n) => CoinsChanged?.Invoke(n);
            Progress.Changed += services.Save.MarkDirty;
            services.Ads.Changed += services.Save.MarkDirty;
            Haptics.Enabled = Data.Settings.VibrationOn;

            services.Puzzle.SessionFinished += OnSessionFinished;
            services.Puzzle.ArrowTapped += OnArrowTapped;
            ShopManager.WandIsWhoosh = SampleLook.Simple; ArrowQuest.Snake.ShapeLibrary.UseObjectMasks = SampleLook.Simple;
            services.Puzzle.Cheer += t => { if (UI != null && UI.Gameplay != null) UI.Gameplay.ShowCheer(t); };
            services.Puzzle.RotateFailed += () => UI.Toast("No clear way for that arrow. Try another one!");
            ApplyArrowLook();
            services.Puzzle.StateChanged += () => UI.Gameplay.Refresh();
            services.Map.LevelTapped += level => StartLevel(level);
            services.Map.LockedTapped += level => UI.Toast($"Complete level {level - 1} to unlock level {level}");
            services.Input.Back += HandleBack;
            services.Input.RestartKey += () => { if (State.Current == GameState.Playing && !TutorialActive) Restart(); };
            services.Input.HintKey += () => { if (State.Current == GameState.Playing && !TutorialActive) UsePowerUp(PowerUp.Hint); };
        }

        // ------------------------------------------------------------------ Boot
        public IEnumerator Boot()
        {
            State.Set(GameState.Splash);
            UI.ShowScreen(UI.Splash);
            UI.Splash.SetProgress(0.1f);
            CurrentStage = LevelCatalog.StageOf(Progress.CurrentLevel);
            ApplyWorldScenery(LevelCatalog.AreaOf(Progress.CurrentLevel));
            UI.Splash.SetProgress(0.35f);
            yield return null;
            yield return Audio.GenerateClips();
            UI.Splash.SetProgress(0.8f);
            // Warm the first levels so the first tap on Play is instant.
            SnakeLevelCache.Get(Progress.CurrentLevel);
            UI.Splash.SetProgress(1f);
            yield return new WaitForSecondsRealtime(0.6f);

            bool firstLaunch = Data.TotalLevelsCompleted == 0 && !Data.TutorialCompleted;
            if (firstLaunch && Config.TutorialEnabled)
            {
                // New players go straight into the interactive tutorial (level 1).
                StartLevel(1);
            }
            else
            {
                OpenMainMenu();
            }
        }

        // ------------------------------------------------------------------ Navigation
        private string _dailyOfferedDay;

        /// <summary>Opens the daily reward by itself the first time the menu is shown on a new day.</summary>
        private void OfferDailyReward()
        {
            string day = System.DateTime.Now.ToString("yyyyMMdd");
            if (_dailyOfferedDay == day || !DailyReward.CanClaim) return;
            _dailyOfferedDay = day;
            UI.OpenPopup(UI.DailyReward);
        }

        public void OpenMainMenu()
        {
            ResumeTime();
            UI.Tutorial.CancelLesson();
            State.Set(GameState.MainMenu);
            Puzzle.Clear();
            Map.Hide();
            ApplyWorldScenery(LevelCatalog.AreaOf(Progress.CurrentLevel), SampleLook.Simple);
            _s.Rig.SnapNext(); // the map lives far away from the valley: cut, don't fly
            _s.Rig.ShowMenuShot(Vector3.zero);
            Ads.SetContext(AdPlacementContext.MainMenu);
            UI.ShowScreen(SampleLook.Simple ? (UIScreen)UI.PathScreen : UI.MainMenu);
            OfferDailyReward();
        }

        public void OpenWorldSelect()
        {
            if (SampleLook.Simple) { OpenMainMenu(); UI.OpenPopup(UI.Levels); return; }
            UI.Tutorial.CancelLesson();
            State.Set(GameState.WorldSelect);
            Map.Hide();
            Ads.SetContext(AdPlacementContext.LevelSelect);
            UI.ShowScreen(UI.WorldSelect);
        }

        /// <summary>Opens the 3D map of a world at a stage (-1 = the stage of the player's next level there).</summary>
        public void OpenLevelSelect(int world, int stage = -1)
        {
            if (SampleLook.Simple) { OpenMainMenu(); UI.OpenPopup(UI.Levels); return; }
            ResumeTime();
            if (!Progress.IsWorldUnlocked(world))
            {
                UI.Toast($"Finish {Worlds[world - 1].Title} to unlock {Worlds[world].Title}");
                return;
            }
            if (stage < 0)
            {
                int current = Progress.CurrentLevel;
                stage = LevelCatalog.WorldOf(current) == world ? LevelCatalog.StageOf(current)
                      : LevelCatalog.WorldOf(current) > world ? LevelCatalog.StagesInWorld(world) - 1 : 0;
            }
            stage = Mathf.Clamp(stage, 0, LevelCatalog.StagesInWorld(world) - 1);
            if (stage > 0 && !Progress.IsStageUnlocked(world, stage))
            {
                UI.Toast($"Finish {EnvironmentCatalog.AreaName(LevelCatalog.AreaIndex(world, stage - 1))} to unlock this area");
                return;
            }
            Progress.SetCurrentWorld(world);
            bool stageChanged = stage != CurrentStage || world != Map.World;
            CurrentStage = stage;
            if (State.Current != GameState.LevelSelect || stageChanged) _s.Rig.SnapNext();
            State.Set(GameState.LevelSelect);
            Puzzle.Clear();
            int area = LevelCatalog.AreaIndex(world, stage);
            ApplyAtmosphere(area);
            Map.Show(world, stage, AreaTheme(area), Progress, Rewards);
            Ads.SetContext(AdPlacementContext.LevelSelect);
            UI.ShowScreen(UI.LevelSelect);
        }

        public void Continue() => StartLevel(Progress.CurrentLevel);

        // ------------------------------------------------------------------ Levels
        /// <summary>True while a level that was already cleared is being played again (Next goes back to the level list).</summary>
        public bool Replaying;

        /// <summary>Plays a cleared level again. Progress stays where it was; rewards are paid again.</summary>
        public void ReplayLevel(int level)
        {
            if (!Progress.IsLevelUnlocked(level)) return;
            UI.ClosePopup(UI.Levels);
            StartLevel(level);
            Replaying = Progress.IsCompleted(level);
        }

        public void StartLevel(int level)
        {
            Replaying = false;
            if (!Progress.IsLevelUnlocked(level))
            {
                UI.Toast($"Level {level} is locked");
                return;
            }
            LevelTag tag = LevelTags.Of(level);
            if (tag != LevelTag.None && State.Current != GameState.Playing)
            {
                // Special level: a warning screen with the rules and the bigger reward first.
                UI.LevelIntro.Present(level, tag, () => PlayLevel(level));
                UI.OpenPopup(UI.LevelIntro);
                return;
            }
            PlayLevel(level);
        }

        /// <summary>Sample app only: jump straight to the dense level 845 (45x45, 103 arrows).</summary>
        public void PlayDenseSample() => PlayLevel(845);

        /// <summary>Sample app only: a huge picture board (index 0 to 2: 64, 80 or 96 cells wide) played with pan and zoom.</summary>
        public string MegaName;

        public void PlayMega(int index)
        {
            MegaName = new[] { "BIG 246", "HUGE 467", "GIANT 676" }[Mathf.Clamp(index, 0, 2)];
            EndTimeAttack(false);
            Mode = PlayMode.Level;
            CurrentTag = LevelTag.None;
            LoadAndPlay(Levels.Get(845), () => SnakeGenerator.GenerateMega(index));
        }

        public void PlayLevel(int level)
        {
            MegaName = null;
            EndTimeAttack(false);
            Mode = PlayMode.Level;
            CurrentTag = LevelTags.Of(level);
            LoadAndPlay(Levels.Get(level), () => SnakeLevelCache.Get(level));
        }

        public void StartDailyChallenge()
        {
            EndTimeAttack(false);
            Mode = PlayMode.Daily;
            CurrentTag = LevelTag.None;
            LevelDefinition def = DailyChallenge.Today();
            LoadAndPlay(def, () => SampleLook.Simple ? SnakeGenerator.GenerateDaily(DailyChallenge.TodayBoardLevel, DailyChallenge.TodayObject) : SnakeLevelCache.Get(DailyChallenge.TodayBoardSeed, LevelTag.None));
        }

        /// <summary>Plays the next level of this week's event.</summary>
        public void StartWeekly()
        {
            if (!WeeklyEventManager.IsUnlocked(Data.HighestUnlockedLevel))
            {
                UI.Toast($"Clear level {WeeklyEventManager.UnlockLevel} to unlock weekly events");
                return;
            }
            if (Weekly.AllCleared) { UI.Toast("Weekly event done! A new one starts in " + Weekly.DaysLeft + " day(s)."); return; }
            EndTimeAttack(false);
            Mode = PlayMode.Weekly;
            WeeklyIndex = Weekly.Cleared;
            CurrentTag = WeeklyEventManager.BoardTag(WeeklyIndex);
            int board = WeeklyEventManager.BoardLevel(Weekly.WeekIndex, WeeklyIndex);
            if (SampleLook.Simple) board = 25 + ((Weekly.WeekIndex * 7 + WeeklyIndex * 11) % 30 + 30) % 30 + WeeklyIndex * 6; // sample: boards sized like normal levels
            var def = new LevelDefinition { Number = 0, WorldIndex = -1, CoinReward = 0, TwoStarBonus = 0, ThreeStarBonus = 0 };
            LoadAndPlay(def, () => SnakeLevelCache.Get(board, CurrentTag));
        }

        // ------------------------------------------------------------------ Time Attack
        /// <summary>Stop of the Time Attack path being played (0 = a free run).</summary>
        public int TaStop;

        public int TaStopStars(int stop)
        {
            for (int s = 3; s >= 1; s--) if (Data.ClaimedRewards.Contains(TimeAttackPath.StarKey(stop, s))) return s;
            return 0;
        }

        /// <summary>Highest stop passed so far.</summary>
        public int TaPassed
        {
            get { int k = 0; while (TaStopStars(k + 1) > 0) k++; return k; }
        }

        public void StartTimeAttackStop(int stop)
        {
            if (stop < 1 || stop > TaPassed + 1) { UI.Toast("Pass stop " + (TaPassed + 1) + " first"); return; }
            StartTimeAttack(stop);
        }

        public void OpenTimeAttackPath()
        {
            ResumeTime();
            UI.Tutorial.CancelLesson();
            State.Set(GameState.MainMenu);
            Puzzle.Clear();
            EndTimeAttack(false);
            Map.Hide();
            ApplyWorldScenery(LevelCatalog.AreaOf(Progress.CurrentLevel), SampleLook.Simple);
            _s.Rig.SnapNext();
            _s.Rig.ShowMenuShot(Vector3.zero);
            Ads.SetContext(AdPlacementContext.MainMenu);
            UI.ShowScreen(UI.TimeAttackPath);
        }

        /// <summary>Opens a path chest (once). Returns false if it is not open yet or already taken.</summary>
        public bool ClaimTaChest(int chest)
        {
            string key = TimeAttackPath.ChestKey(chest);
            if (Data.ClaimedRewards.Contains(key) || TaPassed < chest * TimeAttackPath.ChestEvery) return false;
            if (Rewards.GrantTimeAttack(TimeAttackPath.ChestCoins(chest)) != TransactionResult.Ok) return false;
            Shop.EarnGems(TimeAttackPath.ChestGems(chest), null);
            if (TimeAttackPath.IsBigChest(chest)) Data.InvHint += TimeAttackPath.BigChestHints;
            Data.ClaimedRewards.Add(key);
            Audio.Play(Sfx.Coin);
            _s.Save.SaveNow();
            return true;
        }

        public void StartTimeAttack(int stop = 0)
        {
            if (!SampleLook.Simple && !TimeAttackSession.IsUnlocked(Data.HighestUnlockedLevel))
            {
                UI.Toast($"Clear level {TimeAttackSession.UnlockLevel} to unlock Time Attack");
                return;
            }
            EndTimeAttack(false);
            Mode = PlayMode.TimeAttack;
            CurrentTag = LevelTag.None;
            TaStop = stop;
            TimeAttack = new TimeAttackSession(System.Environment.TickCount & 0x7FFFFFFF, stop);
            Data.TimeAttackPlays++;
            var def = new LevelDefinition { Number = 0, WorldIndex = -1, CoinReward = 0, TwoStarBonus = 0, ThreeStarBonus = 0 };
            LoadAndPlay(def, () => TimeAttack.NextBoard());
        }

        private void Update()
        {
            if (TimeAttack == null || State.Current != GameState.Playing) return;
            TimeAttack.Tick(Time.deltaTime); // scaled time: stops while paused
            if (TimeAttack.Over && Puzzle.InputEnabled) StartCoroutine(TimeAttackOver());
        }

        private void NextTimeAttackBoard()
        {
            TimeAttack.OnBoardCleared();
            Audio.Play(Sfx.Star, 1f, 1.2f);
            UI.Toast($"+{TimeAttackSession.ClearBonusSeconds:0} seconds!", 1f);
            if (TimeAttack.Stop > 0 && TimeAttack.BoardsCleared == TimeAttackPath.TargetBoards(TimeAttack.Stop))
                UI.Toast("Stop passed! Keep going for more stars", 1.6f);
            int area = LevelCatalog.AreaOf(Progress.CurrentLevel);
            Puzzle.Load(CurrentLevel, TimeAttack.NextBoard(), AreaTheme(area), Shop.CurrentTheme);
        }

        private IEnumerator TimeAttackOver()
        {
            Puzzle.InputEnabled = false;
            TimeAttackSession ta = TimeAttack;
            int prevBest = Data.TimeAttackBest;
            bool newBest = ta.Score > prevBest;
            if (newBest) Data.TimeAttackBest = ta.Score;
            int stop = ta.Stop, stopStars = stop > 0 ? TimeAttackPath.StarsFor(stop, ta.BoardsCleared) : 0, chestOpened = 0;
            int coins = stop > 0 ? TimeAttackPath.CoinsFor(stop, stopStars) : TimeAttackSession.CoinsFor(ta.Score);
            if (stop > 0 && stopStars > 0)
            {
                if (TaStopStars(stop) < stopStars) Data.ClaimedRewards.Add(TimeAttackPath.StarKey(stop, stopStars));
                chestOpened = stop % TimeAttackPath.ChestEvery == 0 ? stop / TimeAttackPath.ChestEvery : 0;
            }
            if (coins > 0 && Rewards.GrantTimeAttack(coins) != TransactionResult.Ok) coins = 0;
            int gems = TimeAttackSession.GemsFor(ta.Score, prevBest);
            if (gems > 0 && Shop.EarnGems(gems, null) != TransactionResult.Ok) gems = 0;
            Data.TotalArrowsCleared += ta.ArrowsCleared;
            List<AchievementDefinition> unlocked = Achievements.Evaluate();
            LastShareText = ShareCard.ForTimeAttack(ta.Score, ta.BoardsCleared, newBest);
            _s.Save.SaveNow();
            Cloud.SyncSoon();
            Audio.Play(Sfx.Victory);
            Haptics.Success();
            State.Set(GameState.Victory);
            yield return new WaitForSecondsRealtime(0.6f);
            UI.TimeAttackResult.Present(ta.Score, prevBest, newBest, ta.BoardsCleared, coins, gems + Achievements.LastGems,
                unlocked.ConvertAll(a => a.Title).ToArray());
            if (stop > 0) UI.TimeAttackResult.SetStop(stop, stopStars, TimeAttackPath.TargetBoards(stop), ta.BoardsCleared, chestOpened);
            UI.ShowScreen(UI.TimeAttackResult);
            TimeAttack = null;
            Puzzle.QuickMode = false;
        }

        /// <summary>Stops a running Time Attack (leaving it from the pause menu).</summary>
        private void EndTimeAttack(bool _)
        {
            TimeAttack = null;
            if (Puzzle != null) Puzzle.QuickMode = false;
        }

        private void OnArrowTapped(int id, SnakeTapResult r)
        {
            if (TimeAttack != null)
            {
                if (r == SnakeTapResult.Blocked)
                {
                    TimeAttack.OnBlocked();
                    UI.Toast($"-{TimeAttackSession.MistakePenaltySeconds:0} seconds", 0.8f);
                }
                else if (r == SnakeTapResult.Removed || r == SnakeTapResult.Erased) TimeAttack.OnRemoved();
                UI.Gameplay.Refresh();
                return;
            }
            if (r == SnakeTapResult.Blocked && !TutorialActive) UI.Gameplay.OfferBuyBack();
        }

        /// <summary>Takes back the heart lost on a wrong tap for coins.</summary>
        public void BuyBackHeart()
        {
            if (Puzzle.Board == null || !Puzzle.Board.CanBuyBack) return;
            if (Shop.BuyBackHeart() != TransactionResult.Ok)
            {
                UI.Toast($"You need {ShopManager.BuyBackPrice} coins");
                Audio.Play(Sfx.Blocked);
                return;
            }
            Puzzle.BuyBackHeart();
            _s.Save.MarkDirty();
        }

        // ------------------------------------------------------------------ Settings that change the board
        public void ApplyArrowLook()
        {
            Puzzle.IdleHintsEnabled = Data.Settings.IdleHints;
            Puzzle.ApplyLook(Shop.CurrentTheme, Shop.CurrentSkin, Data.Settings.ColorblindMode);
        }

        public void SetColorblind(bool on) { Data.Settings.ColorblindMode = on; _s.Save.MarkDirty(); ApplyArrowLook(); }
        public void SetIdleHints(bool on) { Data.Settings.IdleHints = on; _s.Save.MarkDirty(); ApplyArrowLook(); }

        /// <summary>Opens the phone's share sheet with the last result (or copies it on desktop).</summary>
        public void ShareResult()
        {
            if (string.IsNullOrEmpty(LastShareText)) return;
            if (!NativeShare.ShareText(LastShareText))
            {
                GUIUtility.systemCopyBuffer = LastShareText;
                UI.Toast("Result copied. Paste it in WhatsApp!");
            }
        }

        private void LoadAndPlay(LevelDefinition def, Func<SnakeLevel> board)
        {
            ResumeTime();
            UI.Tutorial.CancelLesson();
            State.Set(GameState.Loading);
            UI.Transition(() =>
            {
                CurrentLevel = def;
                int area = def.Number > 0 ? LevelCatalog.AreaOf(def.Number)
                         : IsWeekly ? (((Weekly.WeekIndex * 7) % LevelCatalog.AreaCount + LevelCatalog.AreaCount) % LevelCatalog.AreaCount)
                         : LevelCatalog.AreaOf(Progress.CurrentLevel);
                if (def.Number > 0) CurrentStage = LevelCatalog.StageOf(def.Number);
                Map.Hide();
                SampleLook.PlainLevel = Mode == PlayMode.Level;
                ApplyWorldScenery(area, SampleLook.Simple || (SampleLook.IsSampleLevel(def.Number) && Mode == PlayMode.Level));
                _s.Rig.SnapNext();
                Puzzle.QuickMode = IsTimeAttack;
                ApplyArrowLook();
                Puzzle.Load(def, board(), AreaTheme(area), Shop.CurrentTheme);
                _levelStart = Time.unscaledTime;
                if (Mode == PlayMode.Level)
                {
                    // Win streak: free boosters for winning levels in a row.
                    var (h, a, e) = WinStreakBonus.For(Data.WinStreak);
                    if (h + a + e > 0)
                    {
                        Puzzle.GrantStreakBonus(h, a, e);
                        UI.Toast($"{Data.WinStreak} wins in a row! Free booster{(h + a + e > 1 ? "s" : "")} added.", 2f);
                    }
                }
                State.Set(GameState.Playing);
                Ads.SetContext(AdPlacementContext.ActiveGameplay); // no ads during play
                UI.ShowScreen(UI.Gameplay);
                if (Mode == PlayMode.Level && Config.TutorialEnabled)
                {
                    if (def.Number == 1 && !Data.TutorialCompleted) UI.Tutorial.Begin();
                    else if (def.Number == 2 && !Data.ClaimedRewards.Contains(TutorialOverlay.PathTutorialKey)) UI.Tutorial.BeginPathLesson();
                    else if (def.Number == 3 && !Data.ClaimedRewards.Contains(TutorialOverlay.BoosterTutorialKey)) UI.Tutorial.BeginBoosterLesson();
                }
            });
        }

        public void NextLevel()
        {
            if (IsWeekly) { if (Weekly.AllCleared) OpenMainMenu(); else StartWeekly(); return; }
            if (Mode != PlayMode.Level || CurrentLevel == null) { OpenLevelSelect(CurrentWorld); return; }
            if (Replaying) { Replaying = false; OpenMainMenu(); UI.OpenPopup(UI.Levels); return; }
            int next = CurrentLevel.Number + 1;
            if (!Levels.Exists(next)) { UI.Toast("More levels are coming soon!"); OpenMainMenu(); return; }
            if (LevelCatalog.StartsArea(next))
            {
                // A new 3D environment every 10 levels: show its map and celebrate.
                OpenLevelSelect(LevelCatalog.WorldOf(next), LevelCatalog.StageOf(next));
                if (Progress.IsLevelUnlocked(next) && Data.CelebratedArea < LevelCatalog.AreaOf(next))
                {
                    Data.CelebratedArea = LevelCatalog.AreaOf(next);
                    _s.Save.MarkDirty();
                    UI.AreaUnlocked.Present(LevelCatalog.AreaOf(next));
                }
                return;
            }
            Ads.MaybeShowInterstitial(() => StartLevel(next));
        }

        public void RetryLevel()
        {
            if (IsTimeAttack || (State.Current == GameState.Victory && TimeAttack == null && Mode == PlayMode.TimeAttack)) { StartTimeAttack(); return; }
            ResumeTime();
            State.Set(GameState.Playing);
            Puzzle.Restart();
            Ads.SetContext(AdPlacementContext.ActiveGameplay);
            UI.ShowScreen(UI.Gameplay);
        }

        public void QuitToMap()
        {
            ResumeTime();
            if (TimeAttack != null && State.Current == GameState.Paused)
            {
                // Leaving a running Time Attack ends the run and still pays for the score so far.
                UI.ClosePopup(UI.Pause);
                State.Set(GameState.Playing);
                TimeAttack.End();
                StartCoroutine(TimeAttackOver());
                return;
            }
            EndTimeAttack(false);
            if (Mode != PlayMode.Level) OpenMainMenu();
            else if (CurrentLevel != null && CurrentLevel.WorldIndex >= 0) OpenLevelSelect(CurrentLevel.WorldIndex, LevelCatalog.StageOf(CurrentLevel.Number));
            else OpenLevelSelect(CurrentWorld);
        }

        // ------------------------------------------------------------------ In-level actions

        public void Restart()
        {
            if (IsTimeAttack) return; // the clock keeps running: no restarts in Time Attack
            Puzzle.Restart();
        }

        /// <summary>Hint / Auto / Eraser: the level's free allowance first, then the bag; empty → shop.</summary>
        public void UsePowerUp(PowerUp p)
        {
            if (State.Current != GameState.Playing || Puzzle.Board == null) return;
            if (p == PowerUp.Eraser && Puzzle.Board.EraserArmed) { Puzzle.CancelEraser(); return; }
            if (!Puzzle.CanUsePowerUp(p)) { UI.Toast("Not now"); return; }
            if (p == PowerUp.Rotate && Puzzle.RotateArmed) { Puzzle.CancelRotate(); return; }
            if (IsTimeAttack) { UI.Toast("No boosters in Time Attack"); return; }
            if (!Puzzle.ConsumeFree(p) && !Shop.ConsumeOwned(p))
            {
                UI.Toast($"No {ShopManager.NameOf(p)} left. Get more in the shop!");
                OpenShop();
                return;
            }
            Audio.Play(Sfx.Select);
            Puzzle.ApplyPowerUp(p);
            if (p == PowerUp.Eraser) UI.Toast("Tap any arrow to erase it");
            if (p == PowerUp.Rotate) UI.Toast("Tap a blocked arrow to turn it towards a clear way");
        }

        public void OpenShop()
        {
            if (State.Current == GameState.Playing) Puzzle.InputEnabled = false;
            UI.OpenPopup(UI.Shop);
        }

        public void CloseShop()
        {
            UI.ClosePopup(UI.Shop);
            if (State.Current == GameState.Playing && Puzzle.Board != null && !Puzzle.Board.Won && !Puzzle.Board.Lost) Puzzle.InputEnabled = true;
            if (State.Current == GameState.Playing) UI.Gameplay.Refresh();
        }

        /// <summary>Out-of-lives popup: pay coins and continue with every heart back.</summary>
        public bool ReviveFullWithCoins()
        {
            if (Shop.BuyFullLives() != TransactionResult.Ok)
            {
                UI.Toast($"You need {ShopManager.FullLivesPrice} coins");
                Audio.Play(Sfx.Blocked);
                return false;
            }
            ResumeAfterRevive(true);
            return true;
        }

        /// <summary>Out-of-lives popup: watch a rewarded video for +1 life (button only drawn when the ad switch is on).</summary>
        public void ReviveWithAd()
        {
            if (!Ads.CanShowRewarded) { UI.Toast("No video ready, try again"); return; }
            Ads.ShowRewarded(earned => { if (earned) ResumeAfterRevive(false); });
        }

        private void ResumeAfterRevive(bool full)
        {
            _s.Save.SaveNow();
            State.Set(GameState.Playing);
            Ads.SetContext(AdPlacementContext.ActiveGameplay);
            UI.ShowScreen(UI.Gameplay);
            if (full) Puzzle.ReviveFull(); else Puzzle.Revive();
            Audio.Play(Sfx.Unlock);
        }

        /// <summary>Out of hearts: buy one more heart and keep going.</summary>
        public bool Revive(bool withGems)
        {
            TransactionResult r = withGems ? Shop.BuyHeartWithGems() : Shop.BuyHeartWithCoins();
            if (r != TransactionResult.Ok)
            {
                UI.Toast(withGems ? $"You need {ShopManager.HeartGemPrice} gems" : $"You need {ShopManager.HeartCoinPrice} coins");
                Audio.Play(Sfx.Blocked);
                return false;
            }
            _s.Save.SaveNow();
            State.Set(GameState.Playing);
            Ads.SetContext(AdPlacementContext.ActiveGameplay);
            UI.ShowScreen(UI.Gameplay);
            Puzzle.Revive();
            Audio.Play(Sfx.Unlock);
            return true;
        }

        public void Pause()
        {
            if (State.Current != GameState.Playing) return;
            State.Set(GameState.Paused);
            Time.timeScale = 0f;
            Puzzle.InputEnabled = false;
            UI.OpenPopup(UI.Pause);
        }

        public void Resume()
        {
            if (State.Current != GameState.Paused) return;
            UI.ClosePopup(UI.Pause);
            ResumeTime();
            State.Set(GameState.Playing);
            Puzzle.InputEnabled = Puzzle.Board != null && !Puzzle.Board.Won && !Puzzle.Board.Lost;
        }

        private static void ResumeTime() => Time.timeScale = 1f;

        private void OnApplicationPause(bool paused)
        {
            // Browser tab hidden / phone app backgrounded: pause the level automatically.
            if (paused && State.Current == GameState.Playing && !TutorialActive) Pause();
        }

        private void OnApplicationFocus(bool focus)
        {
            if (focus && State.Current == GameState.MainMenu && !UI.AnyPopupOpen) OfferDailyReward();
            if (!focus && Application.platform == RuntimePlatform.WebGLPlayer && State.Current == GameState.Playing && !TutorialActive) Pause();
        }

        // ------------------------------------------------------------------ Finish
        private void OnSessionFinished(bool won)
        {
            SnakeBoard board = Puzzle.Board;
            if (TimeAttack != null)
            {
                if (won && !TimeAttack.Over) NextTimeAttackBoard();
                return;
            }
            Data.TotalMoves += board.Taps;
            if (won)
            {
                Data.TotalArrowsCleared += board.Total;
                StartCoroutine(WinRoutine(board));
            }
            else
            {
                Data.WinStreak = 0;
                StartCoroutine(FailRoutine());
            }
        }

        private IEnumerator WinRoutine(SnakeBoard board)
        {
            int stars = board.Stars;
            var result = new LevelResult
            {
                Level = Mode == PlayMode.Level ? CurrentLevel.Number : 0,
                IsDaily = IsDailyChallenge,
                IsWeekly = IsWeekly,
                WeeklyIndex = WeeklyIndex,
                Tag = CurrentTag,
                Seconds = Time.unscaledTime - _levelStart,
                HeartsLost = board.Mistakes,
                Stars = stars,
                Moves = board.Taps,
                Mistakes = board.Mistakes,
                PictureName = board.Level.PictureName,
                Efficiency = board.Hearts / (float)Mathf.Max(1, board.MaxHearts)
            };

            bool flawless = board.Mistakes == 0 && Puzzle.PowerUpsUsed == 0;
            if (flawless) Data.FlawlessClears++;
            if (IsDailyChallenge)
            {
                result.Daily = DailyChallenge.Complete();
                result.DailyCoins = result.Daily.Coins;
                result.Gems = result.Daily.Gems;
                LastShareText = ShareCard.ForLevel("Daily #" + ShareCard.DailyNumber(Clock.Now), stars,
                    Mathf.Max(0, board.Hearts - board.BoughtBack), board.MaxHearts, result.Seconds, result.Daily.Streak);
            }
            else if (IsWeekly)
            {
                var (wc, wg) = Weekly.Complete(WeeklyIndex);
                result.WeeklyCoins = wc;
                result.WeeklyGems = wg;
                result.Gems = wg;
                LastShareText = ShareCard.ForLevel($"Weekly event {WeeklyIndex + 1}/{WeeklyEventManager.LevelsPerWeek}", stars,
                    Mathf.Max(0, board.Hearts - board.BoughtBack), board.MaxHearts, result.Seconds, 0);
            }
            else
            {
                Data.WinStreak++;
                result.WinStreak = Data.WinStreak;
                if (CurrentTag == LevelTag.Boss) Data.BossLevelsCleared++;
                if (CurrentTag == LevelTag.Extreme) Data.ExtremeLevelsCleared++;
                if (CurrentTag == LevelTag.SuperExtreme) { Data.SuperExtremeLevelsCleared++; Data.BossLevelsCleared++; }
                string title = "Level " + CurrentLevel.Number + (CurrentTag != LevelTag.None ? " (" + LevelTags.Name(CurrentTag) + ")" : "");
                LastShareText = ShareCard.ForLevel(title, stars, Mathf.Max(0, board.Hearts - board.BoughtBack), board.MaxHearts,
                    result.Seconds, Data.WinStreak, "wins in a row");
                result.Completion = Progress.RecordCompletion(CurrentLevel.Number, stars);
                result.Reward = Rewards.GrantLevelReward(CurrentLevel, stars, result.Completion.CompletedWorld, !result.Completion.FirstCompletion);
                result.HasNextLevel = Levels.Exists(CurrentLevel.Number + 1);
                result.Gems = Shop.GrantLevelGems(CurrentLevel.Number, stars, !result.Completion.FirstCompletion);
                if (CurrentLevel.Number == 1) Data.TutorialCompleted = true;
            }
            long before = Currency.Balance;
            List<AchievementDefinition> unlocked = Achievements.Evaluate();
            result.NewAchievements = unlocked.ConvertAll(a => a.Title).ToArray();
            int achievementCoins = 0;
            foreach (AchievementDefinition a in unlocked) achievementCoins += a.CoinReward;
            result.AchievementCoins = achievementCoins;
            result.AchievementGems = Achievements.LastGems;
            Ads.NotifyLevelCompleted();
            _s.Save.SaveNow();
            Cloud.SyncSoon();
            LastResult = result;

            State.Set(GameState.Victory);
            Ads.SetContext(AdPlacementContext.LevelComplete);
            Audio.Play(Sfx.Victory);
            yield return new WaitForSecondsRealtime(0.5f); // the 3D picture reveal already celebrated
            UI.Victory.Present(result);
            UI.ShowScreen(UI.Victory);
            if (TutorialActive) UI.Tutorial.OnVictory();
        }

        private IEnumerator FailRoutine()
        {
            _s.Save.SaveNow();
            State.Set(GameState.Failed);
            Ads.SetContext(AdPlacementContext.LevelFailed);
            Audio.Play(Sfx.Fail);
            yield return new WaitForSecondsRealtime(0.6f);
            UI.ShowScreen(UI.Retry);
        }

        // ------------------------------------------------------------------ Rewards & settings
        public int ClaimDailyReward()
        {
            DailyClaimResult r = DailyReward.Claim(out int amount);
            if (r == DailyClaimResult.Ok)
            {
                _s.Save.SaveNow();
                Audio.Play(Sfx.Coin);
                return amount;
            }
            UI.Toast(r == DailyClaimResult.ClockMovedBackwards ? "Your device date looks wrong" : "Already claimed today. Come back tomorrow!");
            return 0;
        }

        public bool ClaimPathGift(string key, int coins)
        {
            TransactionResult r = Currency.Earn(coins, CoinSource.Milestone, key);
            if (r != TransactionResult.Ok) return false;
            Audio.Play(Sfx.Coin);
            _s.Save.SaveNow();
            return true;
        }

        public bool ClaimChest(int world, int chest)
        {
            TransactionResult r = Rewards.ClaimChest(world, chest, Progress.StarsInWorld(world));
            if (r == TransactionResult.Ok)
            {
                Audio.Play(Sfx.Unlock);
                _s.Save.SaveNow();
                return true;
            }
            UI.Toast(r == TransactionResult.NotEligible ? $"Collect {RewardManager.ChestStars[chest]} stars in this world first" : "Already opened");
            return false;
        }

        public void SetMusic(bool on) { Data.Settings.MusicOn = on; Audio.ApplySettings(); _s.Save.MarkDirty(); }
        public void SetSound(bool on) { Data.Settings.SoundOn = on; _s.Save.MarkDirty(); }
        public void SetVibration(bool on) { Data.Settings.VibrationOn = on; Haptics.Enabled = on; _s.Save.MarkDirty(); }

        /// <summary>Replaces the whole profile with one from the cloud and restarts the scene.</summary>
        public void LoadCloudProfile(PlayerData cloud)
        {
            var settings = Data.Settings.Clone();
            cloud.Settings = settings;
            cloud.Settings.CloudSave = true;
            _s.Save.Replace(cloud);
            _s.Save.SaveNow();
            UnityEngine.SceneManagement.SceneManager.LoadScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene().buildIndex);
        }

        public void SkipTutorial()
        {
            Data.TutorialCompleted = true;
            _s.Save.MarkDirty();
        }

        public void CompleteTutorial()
        {
            Data.TutorialCompleted = true;
            _s.Save.MarkDirty();
        }

        public void ResetProgress()
        {
            var settings = Data.Settings.Clone();
            var fresh = SaveSystem.CreateNew();
            fresh.Settings = settings;
            _s.Save.Replace(fresh);
            _s.Save.SaveNow();
            UnityEngine.SceneManagement.SceneManager.LoadScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene().buildIndex);
        }

        public void SaveNow() => _s.Save.SaveNow();

        // ------------------------------------------------------------------ Environment
        private const int SampleKey = 9000;

        private WorldData ThemeOf(int area, bool sample) => sample ? SampleLook.ThemeFor(AreaTheme(area)) : AreaTheme(area);

        private void ApplyAtmosphere(int area, bool sample = false)
        {
            int key = sample ? SampleKey : area;
            if (_atmosphereWorld == key) return;
            _atmosphereWorld = key;
            _s.Environment.ApplyAtmosphere(ThemeOf(area, sample));
        }

        /// <summary>Shows (building on first use) the gameplay-area scenery of an area. Keeps a few cached.</summary>
        private void ApplyWorldScenery(int world, bool sample = false)
        {
            ApplyAtmosphere(world, sample);
            _s.Environment.SetBackdrop(sample);
            int key = sample ? SampleKey : world;
            if (!_gameplayScenery.ContainsKey(key))
            {
                if (_gameplayScenery.Count >= 3)
                {
                    int drop = -1;
                    foreach (int k in _gameplayScenery.Keys) if (k != key && (drop < 0 || Mathf.Abs(k - key) > Mathf.Abs(drop - key))) drop = k;
                    if (drop >= 0) { Destroy(_gameplayScenery[drop].gameObject); _gameplayScenery.Remove(drop); }
                }
                // Boards grow from 10 to 48 cells, so keep the largest board of this area (its last level)
                // and the camera's view of it free of trees, houses and the river.
                int lastLevel = Mathf.Min(LevelCatalog.TotalLevels, (world + 1) * LevelCatalog.LevelsPerStage);
                float half = Mathf.Max(8.5f, SnakeConfig.For(lastLevel).N * 0.5f + 2.5f);
                float grow = half - 8.5f;
                var river = new List<Vector3>();
                for (int i = 0; i <= 14; i++)
                {
                    float x = Mathf.Lerp(-70f - grow * 2f, 70f + grow * 2f, i / 14f);
                    river.Add(new Vector3(x, 0f, 16f + grow + Mathf.Sin(i * 0.7f) * 4f));
                }
                var area = new EnvironmentBuilder.Area
                {
                    Center = new Vector3(0f, 0f, 14f + grow * 0.5f),
                    HalfWidth = 34f + grow,
                    HalfDepth = 30f + grow,
                    Seed = 100 + world,
                    MountainsMostlyBehind = true,
                    River = river,
                    KeepClear = p =>
                    {
                        // Board plateau and the camera's line of sight to it.
                        if (Mathf.Abs(p.x) < half && p.z < half + 0.5f) return true;
                        if (Mathf.Abs(p.x) < half * 0.6f + Mathf.Max(0f, p.z) * 0.1f && p.z < half + 5.5f) return true;
                        foreach (Vector3 r in river) if ((new Vector2(p.x - r.x, p.z - r.z)).sqrMagnitude < 7f) return true;
                        return false;
                    }
                };
                _gameplayScenery[key] = sample
                    ? new GameObject("SampleScenery").transform // the painted backdrop replaces the 3D scenery
                    : _s.Environment.BuildScenery(transform, ThemeOf(world, sample), area);
            }
            foreach (KeyValuePair<int, Transform> kv in _gameplayScenery) kv.Value.gameObject.SetActive(kv.Key == key);
        }

        // ------------------------------------------------------------------ Back button
        private void HandleBack()
        {
            if (UI.HandleBack()) return;
            switch (State.Current)
            {
                case GameState.Playing: if (!TutorialActive) Pause(); break;
                case GameState.Paused: Resume(); break;
                case GameState.LevelSelect: OpenWorldSelect(); break;
                case GameState.WorldSelect: OpenMainMenu(); break;
                case GameState.Victory:
                case GameState.Failed: QuitToMap(); break;
                case GameState.MainMenu:
                    if (Application.platform == RuntimePlatform.Android) { SaveNow(); Application.Quit(); }
                    break;
            }
        }
    }
}
