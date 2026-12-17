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
            public ArrowSelectionManager Selection;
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
        public RewardManager Rewards { get; private set; }
        public ProgressManager Progress { get; private set; }
        public DailyRewardManager DailyReward { get; private set; }
        public DailyChallengeManager DailyChallenge { get; private set; }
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
        public ArrowSelectionManager Selection => _s.Selection;
        public CameraRig Rig => _s.Rig;

        public LevelDefinition CurrentLevel { get; private set; }
        public bool IsDailyChallenge { get; private set; }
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
            Rewards = new RewardManager(Currency, eco);
            Progress = new ProgressManager(Data, services.Levels.Count);
            DailyReward = new DailyRewardManager(Data, Currency, eco, services.Clock);
            DailyChallenge = new DailyChallengeManager(Data, Rewards, services.Clock);
            Achievements = new AchievementManager(Data, Rewards);

            Currency.Changed += services.Save.MarkDirty;
            Currency.BalanceChanged += (o, n) => CoinsChanged?.Invoke(n);
            Progress.Changed += services.Save.MarkDirty;
            services.Ads.Changed += services.Save.MarkDirty;
            Haptics.Enabled = Data.Settings.VibrationOn;

            services.Puzzle.SessionFinished += OnSessionFinished;
            services.Puzzle.StateChanged += () => UI.Gameplay.Refresh();
            services.Map.LevelTapped += level => StartLevel(level);
            services.Map.LockedTapped += level => UI.Toast($"Complete level {level - 1} to unlock level {level}");
            services.Input.Back += HandleBack;
            services.Input.UndoKey += () => { if (State.Current == GameState.Playing && !TutorialActive) Undo(); };
            services.Input.RestartKey += () => { if (State.Current == GameState.Playing && !TutorialActive) Restart(); };
            services.Input.HintKey += () => { if (State.Current == GameState.Playing && !TutorialActive) UseHint(); };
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
            Levels.GetBoard(Progress.CurrentLevel);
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
                if (DailyReward.CanClaim) UI.OpenPopup(UI.DailyReward);
            }
        }

        // ------------------------------------------------------------------ Navigation
        public void OpenMainMenu()
        {
            ResumeTime();
            State.Set(GameState.MainMenu);
            Puzzle.Clear();
            Map.Hide();
            ApplyWorldScenery(LevelCatalog.AreaOf(Progress.CurrentLevel));
            _s.Rig.SnapNext(); // the map lives far away from the valley: cut, don't fly
            _s.Rig.ShowMenuShot(Vector3.zero);
            Ads.SetContext(AdPlacementContext.MainMenu);
            UI.ShowScreen(UI.MainMenu);
        }

        public void OpenWorldSelect()
        {
            State.Set(GameState.WorldSelect);
            Map.Hide();
            Ads.SetContext(AdPlacementContext.LevelSelect);
            UI.ShowScreen(UI.WorldSelect);
        }

        /// <summary>Opens the 3D map of a world at a stage (-1 = the stage of the player's next level there).</summary>
        public void OpenLevelSelect(int world, int stage = -1)
        {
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
        public void StartLevel(int level)
        {
            if (!Progress.IsLevelUnlocked(level))
            {
                UI.Toast($"Level {level} is locked");
                return;
            }
            IsDailyChallenge = false;
            LoadAndPlay(Levels.Get(level), () => Levels.GetBoard(level));
        }

        public void StartDailyChallenge()
        {
            IsDailyChallenge = true;
            LevelDefinition def = DailyChallenge.Today();
            LoadAndPlay(def, () => def.CreateBoard(Config.Rules));
        }

        private void LoadAndPlay(LevelDefinition def, Func<BoardState> board)
        {
            ResumeTime();
            State.Set(GameState.Loading);
            UI.Transition(() =>
            {
                CurrentLevel = def;
                int area = def.Number > 0 ? LevelCatalog.AreaOf(def.Number) : LevelCatalog.AreaOf(Progress.CurrentLevel);
                if (def.Number > 0) CurrentStage = LevelCatalog.StageOf(def.Number);
                Map.Hide();
                ApplyWorldScenery(area);
                _s.Rig.SnapNext();
                Puzzle.Load(def, board(), AreaTheme(area), Config.Rules);
                _s.Selection.ResetCursor();
                _s.Selection.Enabled = true;
                State.Set(GameState.Playing);
                Ads.SetContext(AdPlacementContext.ActiveGameplay); // no ads during play
                UI.ShowScreen(UI.Gameplay);
                if (!IsDailyChallenge && def.Number == 1 && Config.TutorialEnabled && !Data.TutorialCompleted)
                    UI.Tutorial.Begin();
            });
        }

        public void NextLevel()
        {
            if (IsDailyChallenge || CurrentLevel == null) { OpenLevelSelect(CurrentWorld); return; }
            int next = CurrentLevel.Number + 1;
            if (!Levels.Exists(next)) { UI.Toast("You finished every level. Amazing!"); OpenMainMenu(); return; }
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
            ResumeTime();
            State.Set(GameState.Playing);
            Puzzle.Restart();
            Puzzle.InputEnabled = true;
            _s.Selection.Enabled = true;
            Ads.SetContext(AdPlacementContext.ActiveGameplay);
            UI.ShowScreen(UI.Gameplay);
        }

        public void QuitToMap()
        {
            ResumeTime();
            if (IsDailyChallenge) OpenMainMenu();
            else if (CurrentLevel != null && CurrentLevel.WorldIndex >= 0) OpenLevelSelect(CurrentLevel.WorldIndex, LevelCatalog.StageOf(CurrentLevel.Number));
            else OpenLevelSelect(CurrentWorld);
        }

        // ------------------------------------------------------------------ In-level actions
        public void Undo()
        {
            if (!Puzzle.Undo()) UI.Toast("Nothing to undo");
        }

        public void Restart()
        {
            Puzzle.Restart();
        }

        public int HintCost => CurrentLevel != null && CurrentLevel.IsTutorial ? 0 : Config.Economy.HintCost;

        public void UseHint()
        {
            if (Puzzle.Session == null || Puzzle.Session.Status != SessionStatus.Playing) return;
            int cost = HintCost;
            if (cost > 0 && !Currency.CanAfford(cost))
            {
                UI.Toast($"A hint costs {cost} coins");
                Audio.Play(Sfx.Blocked);
                return;
            }
            if (!Puzzle.ShowHint()) return;
            if (cost > 0) Currency.Spend(cost, SpendReason.Hint);
            Audio.Play(Sfx.Select);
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
            Puzzle.InputEnabled = Puzzle.Session != null && Puzzle.Session.Status == SessionStatus.Playing;
        }

        private static void ResumeTime() => Time.timeScale = 1f;

        private void OnApplicationPause(bool paused)
        {
            // Browser tab hidden / phone app backgrounded: pause the level automatically.
            if (paused && State.Current == GameState.Playing && !TutorialActive) Pause();
        }

        private void OnApplicationFocus(bool focus)
        {
            if (!focus && Application.platform == RuntimePlatform.WebGLPlayer && State.Current == GameState.Playing && !TutorialActive) Pause();
        }

        // ------------------------------------------------------------------ Finish
        private void OnSessionFinished(SessionStatus status)
        {
            _s.Selection.Enabled = false;
            PuzzleSession session = Puzzle.Session;
            Data.TotalMoves += session.Moves;
            Data.TotalArrowsCleared += session.ArrowsCleared;
            if (status == SessionStatus.Won) StartCoroutine(WinRoutine(session));
            else StartCoroutine(FailRoutine());
        }

        private IEnumerator WinRoutine(PuzzleSession session)
        {
            int stars = session.Stars;
            var result = new LevelResult
            {
                Level = IsDailyChallenge ? 0 : CurrentLevel.Number,
                IsDaily = IsDailyChallenge,
                Stars = stars,
                Moves = session.Moves,
                MinMoves = session.MinMoves,
                Efficiency = StarRatingManager.Efficiency(session.MinMoves, session.Moves)
            };

            if (IsDailyChallenge)
            {
                result.DailyCoins = DailyChallenge.Complete();
            }
            else
            {
                result.Completion = Progress.RecordCompletion(CurrentLevel.Number, stars);
                result.Reward = Rewards.GrantLevelReward(CurrentLevel, stars, result.Completion.CompletedWorld);
                result.HasNextLevel = Levels.Exists(CurrentLevel.Number + 1);
                if (CurrentLevel.Number == 1) Data.TutorialCompleted = true;
            }
            long before = Currency.Balance;
            List<AchievementDefinition> unlocked = Achievements.Evaluate();
            result.NewAchievements = unlocked.ConvertAll(a => a.Title).ToArray();
            int achievementCoins = 0;
            foreach (AchievementDefinition a in unlocked) achievementCoins += a.CoinReward;
            result.AchievementCoins = achievementCoins;
            Ads.NotifyLevelCompleted();
            _s.Save.SaveNow();
            LastResult = result;

            State.Set(GameState.Victory);
            Ads.SetContext(AdPlacementContext.LevelComplete);
            Audio.Play(Sfx.Victory);
            Haptics.Success();
            _s.Effects.Confetti(Puzzle.BoardCenter + new Vector3(-2f, 0.5f, -1f));
            _s.Effects.Confetti(Puzzle.BoardCenter + new Vector3(2f, 0.5f, -1f));
            yield return new WaitForSecondsRealtime(0.9f);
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
        private void ApplyAtmosphere(int area)
        {
            if (_atmosphereWorld == area) return;
            _atmosphereWorld = area;
            _s.Environment.ApplyAtmosphere(AreaTheme(area));
        }

        /// <summary>Shows (building on first use) the gameplay-area scenery of an area. Keeps a few cached.</summary>
        private void ApplyWorldScenery(int world)
        {
            ApplyAtmosphere(world);
            if (!_gameplayScenery.ContainsKey(world))
            {
                if (_gameplayScenery.Count >= 3)
                {
                    int drop = -1;
                    foreach (int k in _gameplayScenery.Keys) if (k != world && (drop < 0 || Mathf.Abs(k - world) > Mathf.Abs(drop - world))) drop = k;
                    if (drop >= 0) { Destroy(_gameplayScenery[drop].gameObject); _gameplayScenery.Remove(drop); }
                }
                var river = new List<Vector3>();
                for (int i = 0; i <= 14; i++)
                {
                    float x = Mathf.Lerp(-70f, 70f, i / 14f);
                    river.Add(new Vector3(x, 0f, 16f + Mathf.Sin(i * 0.7f) * 4f));
                }
                var area = new EnvironmentBuilder.Area
                {
                    Center = new Vector3(0f, 0f, 14f),
                    HalfWidth = 34f,
                    HalfDepth = 30f,
                    Seed = 100 + world,
                    MountainsMostlyBehind = true,
                    River = river,
                    KeepClear = p =>
                    {
                        // Board plateau and the camera's line of sight to it.
                        if (Mathf.Abs(p.x) < 8.5f && p.z < 9f) return true;
                        if (Mathf.Abs(p.x) < 5f + Mathf.Max(0f, p.z) * 0.1f && p.z < 14f) return true;
                        foreach (Vector3 r in river) if ((new Vector2(p.x - r.x, p.z - r.z)).sqrMagnitude < 7f) return true;
                        return false;
                    }
                };
                _gameplayScenery[world] = _s.Environment.BuildScenery(transform, AreaTheme(world), area);
            }
            foreach (KeyValuePair<int, Transform> kv in _gameplayScenery) kv.Value.gameObject.SetActive(kv.Key == world);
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
