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
            Shop = new ShopManager(Data, Currency);
            Shop.Changed += services.Save.MarkDirty;
            Shop.Changed += () => { if (State.Current == GameState.Playing) UI.Gameplay.Refresh(); };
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
            LoadAndPlay(Levels.Get(level), () => SnakeLevelCache.Get(level));
        }

        public void StartDailyChallenge()
        {
            IsDailyChallenge = true;
            LevelDefinition def = DailyChallenge.Today();
            DateTime d = Clock.Now.Date;
            int pseudo = 150 + (d.Year * 372 + d.Month * 31 + d.Day) % 700;
            LoadAndPlay(def, () => SnakeLevelCache.Get(pseudo));
        }

        private void LoadAndPlay(LevelDefinition def, Func<SnakeLevel> board)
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
                Puzzle.Load(def, board(), AreaTheme(area), Shop.CurrentTheme);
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

        public void Restart()
        {
            Puzzle.Restart();
        }

        /// <summary>Hint / Auto / Eraser: the level's free allowance first, then the bag; empty → shop.</summary>
        public void UsePowerUp(PowerUp p)
        {
            if (State.Current != GameState.Playing || Puzzle.Board == null) return;
            if (p == PowerUp.Eraser && Puzzle.Board.EraserArmed) { Puzzle.CancelEraser(); return; }
            if (!Puzzle.CanUsePowerUp(p)) { UI.Toast("Not now"); return; }
            if (!Puzzle.ConsumeFree(p) && !Shop.ConsumeOwned(p))
            {
                UI.Toast($"No {p} left. Get more in the shop!");
                OpenShop();
                return;
            }
            Audio.Play(Sfx.Select);
            Puzzle.ApplyPowerUp(p);
            if (p == PowerUp.Eraser) UI.Toast("Tap any arrow to erase it");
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
            if (!focus && Application.platform == RuntimePlatform.WebGLPlayer && State.Current == GameState.Playing && !TutorialActive) Pause();
        }

        // ------------------------------------------------------------------ Finish
        private void OnSessionFinished(bool won)
        {
            SnakeBoard board = Puzzle.Board;
            Data.TotalMoves += board.Taps;
            if (won)
            {
                Data.TotalArrowsCleared += board.Total;
                StartCoroutine(WinRoutine(board));
            }
            else StartCoroutine(FailRoutine());
        }

        private IEnumerator WinRoutine(SnakeBoard board)
        {
            int stars = board.Stars;
            var result = new LevelResult
            {
                Level = IsDailyChallenge ? 0 : CurrentLevel.Number,
                IsDaily = IsDailyChallenge,
                Stars = stars,
                Moves = board.Taps,
                Mistakes = board.Mistakes,
                PictureName = board.Level.PictureName,
                Efficiency = board.Hearts / (float)Mathf.Max(1, board.MaxHearts)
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
                result.Gems = Shop.GrantLevelGems(CurrentLevel.Number, stars);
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
            yield return new WaitForSecondsRealtime(1.1f);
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
