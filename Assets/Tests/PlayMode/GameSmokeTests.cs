using System.Collections;
using ArrowQuest.Core;
using ArrowQuest.Data;
using ArrowQuest.Puzzle;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace ArrowQuest.Tests
{
    /// <summary>
    /// End-to-end smoke test: boots the whole game (with an in-memory save), starts level 1,
    /// solves it through the real PuzzleManager (animations included) and expects the victory state.
    /// </summary>
    public class GameSmokeTests
    {
        private GameObject _root;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            GameBootstrapper.StorageOverride = new MemorySaveStorage();
            _root = new GameObject("Test Bootstrapper");
            _root.AddComponent<GameBootstrapper>();
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Time.timeScale = 1f;
            GameBootstrapper.StorageOverride = null;
            if (_root != null) Object.Destroy(_root);
            foreach (var cam in Object.FindObjectsByType<Camera>(FindObjectsSortMode.None)) Object.Destroy(cam.gameObject);
            yield return null;
        }

        private static IEnumerator WaitFor(System.Func<bool> condition, float seconds)
        {
            float t = 0f;
            while (!condition() && t < seconds)
            {
                t += Time.unscaledDeltaTime;
                yield return null;
            }
        }

        [UnityTest]
        public IEnumerator Boot_ThenSolveLevelOne_ReachesVictory()
        {
            GameManager game = GameBootstrapper.Game;
            Assert.IsNotNull(game, "GameManager was not created");

            // Fresh save -> first launch goes straight into level 1 with the tutorial.
            yield return WaitFor(() => game.State.Current == GameState.Playing, 20f);
            Assert.AreEqual(GameState.Playing, game.State.Current, "Level did not start");
            yield return WaitFor(() => !game.UI.IsTransitioning, 3f);
            Assert.IsNotNull(game.Puzzle.Session);
            Assert.AreEqual(1, game.CurrentLevel.Number);

            SolveResult solution = PuzzleSolver.Solve(game.Puzzle.Session.Board, game.Puzzle.Session.Rules);
            Assert.IsTrue(solution.Solved);
            foreach (int id in solution.Solution)
            {
                game.Puzzle.TapArrow(id);
                yield return new WaitForSecondsRealtime(0.6f);
            }

            yield return WaitFor(() => game.State.Current == GameState.Victory, 5f);
            Assert.AreEqual(GameState.Victory, game.State.Current);
            Assert.AreEqual(3, game.Data.GetStars(1));
            Assert.IsTrue(game.Progress.IsLevelUnlocked(2));
            Assert.Greater(game.Currency.Balance, 100);
        }
    }
}
