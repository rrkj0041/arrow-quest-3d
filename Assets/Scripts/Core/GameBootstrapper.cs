using ArrowQuest.Audio;
using ArrowQuest.Controls;
using ArrowQuest.Data;
using ArrowQuest.Gameplay;
using ArrowQuest.Monetization;
using ArrowQuest.Progression;
using ArrowQuest.UI;
using ArrowQuest.Visuals;
using UnityEngine;

namespace ArrowQuest.Core
{
    /// <summary>
    /// Composition root. Creates every system in a fixed order and wires dependencies
    /// explicitly. It sits on one GameObject in the Main scene (the editor setup does this);
    /// if a scene has none, <see cref="AutoCreate"/> adds one so pressing Play always works.
    /// The whole game lives in this one scene: screens are UI states, which keeps WebGL
    /// loading fast and transitions instant.
    /// </summary>
    [DefaultExecutionOrder(-1000)]
    public sealed class GameBootstrapper : MonoBehaviour
    {
        public static GameManager Game { get; private set; }

        /// <summary>Tests set this before creating a bootstrapper so they never touch the real save file.</summary>
        public static ArrowQuest.Data.ISaveStorage StorageOverride;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoCreate()
        {
            if (Object.FindObjectsByType<GameBootstrapper>(FindObjectsSortMode.None).Length > 0) return;
            // The Unity Test Runner's own scene: tests create the game themselves.
            if (UnityEngine.SceneManagement.SceneManager.GetActiveScene().name.StartsWith("InitTestScene")) return;
            new GameObject("ArrowQuest Bootstrapper").AddComponent<GameBootstrapper>();
        }

        private void Awake()
        {
            Build();
        }

        private void Build()
        {
            GameConfig config = GameConfig.LoadOrDefault();
            MobileOptimizer.Apply(config.TargetFrameRate, config.EnableShadows);

            // Data
            string tourFolder = ScreenshotTour.RequestedFolder();
            if (tourFolder != null && StorageOverride == null) StorageOverride = new MemorySaveStorage();
            var save = gameObject.AddComponent<SaveService>();
            save.Initialize(StorageOverride ?? new FileSaveStorage());
            gameObject.AddComponent<SceneLoader>();
            WorldData[] worlds = WorldData.LoadAll();
            var levels = new LevelRepository(LevelDatabase.LoadOrDefault(), config.Rules);

            // Visual foundation
            var materials = new MaterialLibrary();
            var env = new EnvironmentBuilder(materials, Application.isMobilePlatform ? config.MaxSnowParticles / 2 : config.MaxSnowParticles);
            Camera cam = env.BuildCore(transform, config.EnableShadows);
            var rig = cam.gameObject.AddComponent<CameraRig>();
            rig.Initialize(cam);

            var fx = new GameObject("Effects").AddComponent<EffectsManager>();
            fx.transform.SetParent(transform, false);
            fx.Initialize(materials);

            // Audio
            var audio = new GameObject("Audio").AddComponent<AudioManager>();
            audio.transform.SetParent(transform, false);
            audio.Initialize(SoundSettings.LoadOrDefault(), save.Data.Settings);
            UIButtonFx.Audio = audio;

            // Input
            var input = gameObject.AddComponent<InputManager>();

            // Gameplay
            var pool = new GameObject("ArrowPool").AddComponent<ArrowPool>();
            pool.transform.SetParent(transform, false);
            pool.Initialize(materials, 40);

            var puzzle = new GameObject("Puzzle").AddComponent<PuzzleManager>();
            puzzle.transform.SetParent(transform, false);
            puzzle.Initialize(materials, fx, audio, pool, rig, config);

            var selection = puzzle.gameObject.AddComponent<ArrowSelectionManager>();
            selection.Initialize(puzzle, input, cam);

            var map = new GameObject("WorldMap").AddComponent<WorldMapView>();
            map.transform.SetParent(transform, false);
            map.Initialize(materials, env, rig, input);

            // Ads (abstracted; simulated test provider by default, never during gameplay)
            AdsConfig adsConfig = AdsConfig.LoadOrDefault();
            var ads = new GameObject("Ads").AddComponent<AdsManager>();
            ads.transform.SetParent(transform, false);

            // Game + UI
            var game = gameObject.AddComponent<GameManager>();
            var ui = new GameObject("UI").AddComponent<UIManager>();
            ui.transform.SetParent(transform, false);
            Game = game;

            game.Initialize(new GameManager.Services
            {
                Config = config,
                Save = save,
                Clock = new DeviceClock(),
                Levels = levels,
                Worlds = worlds,
                Audio = audio,
                Ads = ads,
                Puzzle = puzzle,
                Selection = selection,
                Input = input,
                Rig = rig,
                Environment = env,
                Map = map,
                Effects = fx,
                UI = ui,
                Leaderboard = new OfflineLeaderboardProvider()
            });
            ads.Initialize(adsConfig, save.Data, config.AdFrequency, game.Clock, AdsManager.CreateProvider(adsConfig, transform));
            ui.Build(game);
            StartCoroutine(game.Boot());
            if (tourFolder != null) gameObject.AddComponent<ScreenshotTour>().Begin(game, tourFolder);
        }
    }
}
