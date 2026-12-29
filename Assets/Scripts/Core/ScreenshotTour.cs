using System;
using System.Collections;
using System.IO;
using ArrowQuest.Economy;
using ArrowQuest.Snake;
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
        private int _superSize = 1;

        public static string RequestedFolder()
        {
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
                if (args[i] == "-screenshotTour") return args[i + 1];
            return null;
        }

        /// <summary>Optional <c>-shotSuperSize N</c> (1 to 4): saves each shot at N times the window size.</summary>
        private static int SuperSizeArg()
        {
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
                if (args[i] == "-shotSuperSize" && int.TryParse(args[i + 1], out int n)) return Mathf.Clamp(n, 1, 4);
            return 1;
        }

        public void Begin(GameManager game, string folder)
        {
            _dir = folder;
            _superSize = SuperSizeArg();
            Directory.CreateDirectory(_dir);
            StartCoroutine(Run(game));
        }

        private IEnumerator Shot(string name)
        {
            yield return new WaitForSecondsRealtime(0.9f);
            yield return new WaitForEndOfFrame();
            string path = Path.Combine(_dir, $"{++_index:00}_{name}.png");
            Texture2D tex;
            if (_superSize > 1)
            {
                // Store screenshots: render at N x the window size (e.g. 540x960 -> 1080x1920).
                tex = ScreenCapture.CaptureScreenshotAsTexture(_superSize);
            }
            else
            {
                tex = new Texture2D(Screen.width, Screen.height, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, Screen.width, Screen.height), 0, 0);
                tex.Apply();
            }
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

        private static int FirstBlocked(SnakeBoard b)
        {
            if (b == null) return 0;
            for (int r = 0; r < b.N; r++)
                for (int c = 0; c < b.N; c++)
                {
                    int id = b.IdAt(r, c);
                    if (id > 0 && !b.IsFree(id)) return id;
                }
            return 0;
        }

        private static bool HasArg(string name)
        {
            foreach (string a in Environment.GetCommandLineArgs()) if (a == name) return true;
            return false;
        }

        /// <summary>Quick frame without the 0.9 s settle, for catching animations.</summary>
        private IEnumerator Frame(string name)
        {
            yield return new WaitForEndOfFrame();
            Texture2D tex = ScreenCapture.CaptureScreenshotAsTexture(_superSize);
            File.WriteAllBytes(Path.Combine(_dir, $"{++_index:000}_{name}.png"), tex.EncodeToPNG());
            Destroy(tex);
        }

        private IEnumerator Burst(string name, int count, float gap)
        {
            for (int i = 0; i < count; i++)
            {
                yield return Frame(name + "_" + i);
                yield return new WaitForSecondsRealtime(gap);
            }
        }

        /// <summary>-feelTour: plays level 30 with a wrong tap, a chain release and the Bravo cheer, capturing quick frames.</summary>
        private IEnumerator RunFeel(GameManager g)
        {
            yield return WaitFor(() => g.State.Current == GameState.Playing, 30f);
            yield return WaitFor(() => !g.UI.IsTransitioning, 5f);
            g.UI.Tutorial.Hide(true);
            g.TutorialActive = false;
            g.PlayLevel(30);
            yield return WaitFor(() => g.State.Current == GameState.Playing && !g.UI.IsTransitioning, 15f);
            yield return new WaitForSecondsRealtime(1.5f);
            bool cheer = false;
            g.Puzzle.Cheer += t => cheer = true;
            g.Puzzle.TapFilter = null;
            var b = g.Puzzle.Board;
            int blocked = FirstBlocked(b);
            yield return Frame("0_before");
            if (blocked > 0)
            {
                g.Puzzle.TapArrow(blocked);
                yield return Burst("wrong", 7, 0.07f);
            }
            int guard = 0;
            bool shotTrail = false;
            while (g.Puzzle.Board != null && !g.Puzzle.Board.Won && g.State.Current == GameState.Playing && guard++ < 120)
            {
                var free = g.Puzzle.Board.FreeIds();
                int pick = 0;
                foreach (int id in free) if (id != blocked) { pick = id; break; }
                if (pick == 0) { yield return new WaitForSecondsRealtime(0.4f); continue; }
                cheer = false;
                g.Puzzle.TapArrow(pick);
                if (!shotTrail) { shotTrail = true; yield return Burst("exit", 8, 0.05f); }
                yield return new WaitForSecondsRealtime(0.12f);
                if (cheer) yield return Burst("cheer", 6, 0.12f);
                if (blocked > 0 && g.Puzzle.Board.IsFree(blocked)) { yield return Burst("release", 10, 0.1f); blocked = -1; }
            }
            yield return new WaitForSecondsRealtime(1f);
            yield return Burst("end", 2, 0.5f);
            Application.Quit();
        }

        /// <summary>-halfTour N: plays level N, clears about 60% of its arrows, captures the board.</summary>
        private IEnumerator RunHalf(GameManager g, int level)
        {
            yield return WaitFor(() => g.State.Current == GameState.Playing, 30f);
            yield return WaitFor(() => !g.UI.IsTransitioning, 5f);
            g.UI.Tutorial.Hide(true);
            g.TutorialActive = false;
            g.PlayLevel(level);
            yield return WaitFor(() => g.State.Current == GameState.Playing && !g.UI.IsTransitioning, 15f);
            yield return new WaitForSecondsRealtime(2.0f);
            g.Puzzle.TapFilter = null;
            yield return Frame("0_full");
            int total = g.Puzzle.Board.Level.Pieces.Count, taps = 0, guard = 0;
            while (taps < total * 0.6f && guard++ < 400 && g.Puzzle.Board != null)
            {
                foreach (int id in g.Puzzle.Board.FreeIds()) { g.Puzzle.TapArrow(id); taps++; break; }
                yield return new WaitForSecondsRealtime(0.09f);
            }
            yield return new WaitForSecondsRealtime(2.0f);
            yield return Frame("1_half");
            Application.Quit();
        }

        private IEnumerator RunDaily(GameManager g)
        {
            yield return WaitFor(() => g.State.Current == GameState.Playing, 30f);
            yield return WaitFor(() => !g.UI.IsTransitioning, 5f);
            g.UI.Tutorial.Hide(true);
            g.TutorialActive = false;
            g.OpenMainMenu();
            yield return new WaitForSecondsRealtime(1.5f);
            yield return Frame("0_open_popup" + g.UI.AnyPopupOpen + "_can" + g.DailyReward.CanClaim);
            g.UI.DailyReward.DebugClaim();
            yield return new WaitForSecondsRealtime(0.7f);
            yield return Frame("1_claimed_popup" + g.UI.AnyPopupOpen);
            yield return new WaitForSecondsRealtime(2.2f);
            yield return Frame("2_after_popup" + g.UI.AnyPopupOpen);
            Application.Quit();
        }

        private IEnumerator RunDailyBoard(GameManager g)
        {
            yield return WaitFor(() => g.State.Current == GameState.Playing, 30f);
            yield return WaitFor(() => !g.UI.IsTransitioning, 5f);
            g.UI.Tutorial.Hide(true);
            g.TutorialActive = false;
            g.StartDailyChallenge();
            yield return new WaitForSecondsRealtime(2.5f);
            yield return Frame("0_daily_board");
            Application.Quit();
        }

        private IEnumerator RunTaPath(GameManager g)
        {
            yield return WaitFor(() => g.State.Current == GameState.Playing, 30f);
            yield return WaitFor(() => !g.UI.IsTransitioning, 5f);
            g.UI.Tutorial.Hide(true);
            g.TutorialActive = false;
            for (int i = 1; i <= 8; i++) g.Data.ClaimedRewards.Add(Progression.TimeAttackPath.StarKey(i, 1 + (i * 5) % 3));
            g.Data.TimeAttackBest = 2450;
            g.OpenTimeAttackPath();
            yield return new WaitForSecondsRealtime(1.5f);
            yield return Frame("0_ta_path");
            g.StartTimeAttackStop(9);
            yield return WaitFor(() => g.State.Current == GameState.Playing && !g.UI.IsTransitioning, 10f);
            yield return new WaitForSecondsRealtime(1.5f);
            for (int i = 0; i < 4 && g.Puzzle.Board != null; i++)
            {
                var free = g.Puzzle.Board.FreeIds();
                if (free.Count == 0) break;
                g.Puzzle.TapArrow(free[0]);
                yield return new WaitForSecondsRealtime(0.3f);
            }
            yield return Frame("1_ta_play");
            if (g.TimeAttack != null) g.TimeAttack.End();
            yield return WaitFor(() => g.State.Current == GameState.Victory, 5f);
            yield return new WaitForSecondsRealtime(1.5f);
            yield return Frame("2_ta_result");
            Application.Quit();
        }

        private IEnumerator RunWeekly(GameManager g)
        {
            yield return WaitFor(() => g.State.Current == GameState.Playing, 30f);
            yield return WaitFor(() => !g.UI.IsTransitioning, 5f);
            g.UI.Tutorial.Hide(true);
            g.TutorialActive = false;
            g.Data.HighestUnlockedLevel = 40;
            for (int i = 0; i < 5; i++)
            {
                g.Data.WeeklyEventWeek = g.Weekly.WeekIndex;
                g.Data.WeeklyEventCleared = i;
                g.StartWeekly();
                yield return WaitFor(() => g.State.Current == GameState.Playing && !g.UI.IsTransitioning, 10f);
                yield return new WaitForSecondsRealtime(2.0f);
                yield return Frame("w" + i);
            }
            Application.Quit();
        }

        private IEnumerator RunPath(GameManager g)
        {
            yield return WaitFor(() => g.State.Current == GameState.Playing, 30f);
            yield return WaitFor(() => !g.UI.IsTransitioning, 5f);
            g.UI.Tutorial.Hide(true);
            g.TutorialActive = false;
            g.Data.HighestUnlockedLevel = 22;
            for (int i = 1; i <= 21; i++) g.Data.LevelStars[i] = 1 + (i * 7) % 3;
            g.OpenMainMenu();
            yield return new WaitForSecondsRealtime(1.5f);
            if (g.UI.AnyPopupOpen) g.UI.ClosePopup(g.UI.DailyReward);
            yield return new WaitForSecondsRealtime(0.8f);
            yield return Frame("0_path");
            Application.Quit();
        }
        private IEnumerator RunLevelsList(GameManager g)
        {
            yield return WaitFor(() => g.State.Current == GameState.Playing, 30f);
            yield return WaitFor(() => !g.UI.IsTransitioning, 5f);
            g.UI.Tutorial.Hide(true);
            g.TutorialActive = false;
            g.Data.HighestUnlockedLevel = 26;
            for (int i = 1; i <= 24; i++) g.Data.LevelStars[i] = 1 + (i * 7) % 3;
            g.OpenMainMenu();
            yield return new WaitForSecondsRealtime(1f);
            g.UI.OpenPopup(g.UI.Levels);
            yield return new WaitForSecondsRealtime(1.2f);
            yield return Frame("0_levels");
            Application.Quit();
        }

        private IEnumerator Run(GameManager g)
        {
            if (HasArg("-pathTour")) { yield return RunPath(g); yield break; }
            if (HasArg("-dailyTour")) { yield return RunDaily(g); yield break; }
            if (HasArg("-taPathTour")) { yield return RunTaPath(g); yield break; }
            if (HasArg("-weeklyTour")) { yield return RunWeekly(g); yield break; }
            if (HasArg("-dailyBoardTour")) { yield return RunDailyBoard(g); yield break; }
            if (HasArg("-levelsTour")) { yield return RunLevelsList(g); yield break; }
            string[] ha = System.Environment.GetCommandLineArgs();
            if (HasArg("-colorblind")) g.SetColorblind(true);
            for (int i = 0; i < ha.Length - 1; i++)
                if (ha[i] == "-halfTour" && int.TryParse(ha[i + 1], out int hl)) { yield return RunHalf(g, hl); yield break; }
            if (HasArg("-feelTour")) { yield return RunFeel(g); yield break; }
            if (HasArg("-megaTour"))
            {
                yield return WaitFor(() => g.State.Current == GameState.Playing, 30f);
                yield return WaitFor(() => !g.UI.IsTransitioning, 5f);
                g.UI.Tutorial.Hide(true);
                g.TutorialActive = false;
                for (int i = 0; i < SnakeGenerator.MegaCount; i++)
                {
                    g.PlayMega(i);
                    yield return WaitFor(() => g.State.Current == GameState.Playing && !g.UI.IsTransitioning, 20f);
                    yield return new WaitForSecondsRealtime(1.5f);
                    float t0 = Time.realtimeSinceStartup; int f0 = Time.frameCount;
                    yield return new WaitForSecondsRealtime(3f);
                    float fps = (Time.frameCount - f0) / (Time.realtimeSinceStartup - t0);
                    Debug.Log($"[MegaTour] mega {i}: arrows {g.Puzzle.Board.Remaining}, fps {fps:0.0}");
                    yield return Frame("mega" + i);
                }
                Application.Quit();
                yield break;
            }
            yield return new WaitForSecondsRealtime(0.3f);
            yield return Shot("splash");
            yield return WaitFor(() => g.State.Current == GameState.Playing, 30f);
            yield return WaitFor(() => !g.UI.IsTransitioning, 5f);
            yield return Shot("tutorial_level1");

            g.UI.Tutorial.Hide(true);
            g.TutorialActive = false;
            g.Puzzle.TapFilter = null;
            g.UI.Gameplay.SetTutorialLock(false);
            int blocked = FirstBlocked(g.Puzzle.Board);
            if (blocked > 0) g.Puzzle.TapArrow(blocked); // blocked first, to capture the bounce
            yield return new WaitForSecondsRealtime(0.2f);
            yield return Shot("blocked_move");
            yield return new WaitForSecondsRealtime(0.5f);
            int guard = 0;
            while (g.Puzzle.Board != null && g.Puzzle.Board.Remaining > 0 && guard++ < 400)
            {
                var free = g.Puzzle.Board.FreeIds();
                if (free.Count == 0) break;
                g.Puzzle.TapArrow(free[0]);
                if (guard == 4) yield return Shot("slide_out");
                yield return new WaitForSecondsRealtime(0.25f);
            }
            yield return new WaitForSecondsRealtime(1.2f);
            yield return Shot("picture_reveal");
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
            g.UsePowerUp(PowerUp.Hint);
            yield return Shot("hint");
            g.OpenShop();
            yield return Shot("shop");
            g.CloseShop();
            // Spend every heart on blocked taps to show the out-of-hearts screen.
            for (int i = 0; i < 6 && g.Puzzle.Board != null && !g.Puzzle.Board.Lost; i++)
            {
                int id = FirstBlocked(g.Puzzle.Board);
                if (id <= 0) break;
                g.Puzzle.TapArrow(id);
                yield return new WaitForSecondsRealtime(0.6f);
            }
            yield return WaitFor(() => g.State.Current == GameState.Failed, 4f);
            yield return Shot("out_of_hearts");
            g.RetryLevel();
            yield return new WaitForSecondsRealtime(0.3f);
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
            g.Rig.ZoomBoard(2.5f, new Vector2(Screen.width * 0.5f, Screen.height * 0.5f));
            yield return Shot("zoomed_level995");
            g.OpenWorldSelect();
            yield return Shot("world_select_all");
            g.OpenLevelSelect(5, 2);
            yield return Shot("map_autumn_area3");
            g.UI.AreaUnlocked.Present(Progression.LevelCatalog.AreaOf(721));
            yield return Shot("area_unlocked_popup");
            g.UI.CloseAllPopups();
            g.OpenLevelSelect(8, 3);
            yield return Shot("map_marsh_night");

            // 2.1 screens: main menu with Time Attack / Weekly open, the weekly event,
            // a special-level warning, and a Time Attack run with its result.
            g.OpenMainMenu();
            yield return Shot("main_menu_unlocked");
            g.UI.OpenPopup(g.UI.WeeklyEvent);
            yield return Shot("weekly_event");
            g.UI.CloseAllPopups();
            g.StartLevel(10); // Boss: shows the warning screen first
            yield return Shot("boss_intro");
            g.UI.CloseAllPopups();
            g.StartLevel(50); // Super Extreme
            yield return Shot("super_extreme_intro");
            g.UI.CloseAllPopups();

            g.StartTimeAttack();
            yield return WaitFor(() => g.State.Current == GameState.Playing && !g.UI.IsTransitioning, 10f);
            for (int i = 0; i < 3 && g.Puzzle.Board != null; i++)
            {
                var free = g.Puzzle.Board.FreeIds();
                if (free.Count == 0) break;
                g.Puzzle.TapArrow(free[0]);
                yield return new WaitForSecondsRealtime(0.3f);
            }
            yield return Shot("time_attack");
            if (g.TimeAttack != null) g.TimeAttack.End();
            yield return WaitFor(() => g.State.Current == GameState.Victory, 5f);
            yield return new WaitForSecondsRealtime(1.0f);
            yield return Shot("time_attack_result");

            Debug.Log("[ScreenshotTour] done");
            Application.Quit();
        }
    }
}
