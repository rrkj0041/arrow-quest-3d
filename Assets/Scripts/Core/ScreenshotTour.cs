using System;
using System.Collections;
using System.IO;
using ArrowQuest.Puzzle;
using UnityEngine;

namespace ArrowQuest.Core
{
    /// <summary>
    /// QA helper: when the player is started with <c>-screenshotTour &lt;folder&gt;</c>, it walks
    /// through every screen, plays level 1, and saves a PNG of each step, then quits.
    /// Does nothing in normal runs. Uses an in-memory save so it never touches player progress.
    /// </summary>
    public sealed class ScreenshotTour : MonoBehaviour
    {
        private string _dir;
        private int _index;

        public static string RequestedFolder()
        {
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
                if (args[i] == "-screenshotTour") return args[i + 1];
            return null;
        }

        public void Begin(GameManager game, string folder)
        {
            _dir = folder;
            Directory.CreateDirectory(_dir);
            StartCoroutine(Run(game));
        }

        private IEnumerator Shot(string name)
        {
            yield return new WaitForSecondsRealtime(0.9f);
            yield return new WaitForEndOfFrame();
            string path = Path.Combine(_dir, $"{++_index:00}_{name}.png");
            var tex = new Texture2D(Screen.width, Screen.height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, Screen.width, Screen.height), 0, 0);
            tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Destroy(tex);
            Debug.Log("[ScreenshotTour] " + path);
            yield return new WaitForSecondsRealtime(0.3f);
        }

        private static IEnumerator WaitFor(Func<bool> cond, float timeout)
        {
            float t = 0f;
            while (!cond() && t < timeout) { t += Time.unscaledDeltaTime; yield return null; }
        }

        private IEnumerator Run(GameManager g)
        {
            yield return new WaitForSecondsRealtime(0.3f);
            yield return Shot("splash");
            yield return WaitFor(() => g.State.Current == GameState.Playing, 30f);
            yield return WaitFor(() => !g.UI.IsTransitioning, 5f);
            yield return Shot("tutorial_level1");

            SolveResult sol = PuzzleSolver.Solve(g.Puzzle.Session.Board, g.Puzzle.Session.Rules);
            g.Puzzle.TapArrow(0); // blocked first, to capture the bounce
            yield return new WaitForSecondsRealtime(0.15f);
            yield return Shot("blocked_move");
            foreach (int id in sol.Solution)
            {
                g.Puzzle.TapArrow(id);
                yield return new WaitForSecondsRealtime(0.7f);
            }
            yield return WaitFor(() => g.State.Current == GameState.Victory, 8f);
            yield return new WaitForSecondsRealtime(2.5f);
            yield return Shot("victory");

            g.UI.Tutorial.Hide(true);
            g.TutorialActive = false;
            g.OpenMainMenu();
            yield return Shot("main_menu");
            g.UI.OpenPopup(g.UI.DailyReward);
            yield return Shot("daily_reward");
            g.UI.CloseAllPopups();
            g.UI.OpenPopup(g.UI.Settings);
            yield return Shot("settings");
            g.UI.CloseAllPopups();
            g.UI.OpenPopup(g.UI.Achievements);
            yield return Shot("achievements");
            g.UI.CloseAllPopups();
            g.OpenWorldSelect();
            yield return Shot("world_select");
            g.OpenLevelSelect(0);
            yield return Shot("level_select_map");

            g.StartLevel(2);
            yield return WaitFor(() => g.State.Current == GameState.Playing && !g.UI.IsTransitioning, 10f);
            yield return Shot("gameplay_level2");
            g.UseHint();
            yield return Shot("hint");
            g.Pause();
            yield return Shot("pause");
            g.Resume();

            g.StartLevel(2); // replay route to a medium level for a bigger board
            yield return new WaitForSecondsRealtime(0.2f);
            g.Data.HighestUnlockedLevel = 30;
            g.StartLevel(30);
            yield return WaitFor(() => g.State.Current == GameState.Playing && !g.UI.IsTransitioning, 10f);
            yield return Shot("gameplay_level30");

            // Environment tour: one new area every 10 levels, ten biomes with different moods.
            g.Data.HighestUnlockedLevel = Progression.LevelCatalog.TotalLevels;
            g.Data.HighestUnlockedWorld = Progression.LevelCatalog.WorldCount - 1;
            foreach (int level in new[] { 15, 105, 235, 345, 465, 525, 615, 735, 845, 995 })
            {
                g.StartLevel(level);
                yield return new WaitForSecondsRealtime(0.4f);
                yield return WaitFor(() => g.State.Current == GameState.Playing && !g.UI.IsTransitioning, 15f);
                yield return Shot("env_level" + level);
            }
            g.OpenWorldSelect();
            yield return Shot("world_select_all");
            g.OpenLevelSelect(5, 2);
            yield return Shot("map_autumn_area3");
            g.UI.AreaUnlocked.Present(Progression.LevelCatalog.AreaOf(721));
            yield return Shot("area_unlocked_popup");
            g.UI.CloseAllPopups();
            g.OpenLevelSelect(8, 3);
            yield return Shot("map_marsh_night");

            Debug.Log("[ScreenshotTour] done");
            Application.Quit();
        }
    }
}
