using System.Collections.Generic;
using ArrowQuest.Generation;
using ArrowQuest.Progression;
using ArrowQuest.Puzzle;
using NUnit.Framework;

namespace ArrowQuest.Tests
{
    public class ArrowDirectionTests
    {
        [Test]
        public void Directions_HaveCorrectDeltas()
        {
            Assert.AreEqual((0, 1), (ArrowDirection.Up.Dx(), ArrowDirection.Up.Dy()));
            Assert.AreEqual((1, 0), (ArrowDirection.Right.Dx(), ArrowDirection.Right.Dy()));
            Assert.AreEqual((0, -1), (ArrowDirection.Down.Dx(), ArrowDirection.Down.Dy()));
            Assert.AreEqual((-1, 0), (ArrowDirection.Left.Dx(), ArrowDirection.Left.Dy()));
        }

        [Test]
        public void Opposite_IsSymmetric()
        {
            foreach (ArrowDirection d in new[] { ArrowDirection.Up, ArrowDirection.Right, ArrowDirection.Down, ArrowDirection.Left })
                Assert.AreEqual(d, d.Opposite().Opposite());
            Assert.AreEqual(ArrowDirection.Down, ArrowDirection.Up.Opposite());
        }

        [Test]
        public void Chars_RoundTrip()
        {
            foreach (ArrowDirection d in new[] { ArrowDirection.Up, ArrowDirection.Right, ArrowDirection.Down, ArrowDirection.Left })
            {
                Assert.IsTrue(ArrowDirectionUtil.TryFromChar(d.ToChar(), out ArrowDirection back));
                Assert.AreEqual(d, back);
            }
        }
    }

    public class MovementTests
    {
        // Row 1 (top to bottom): "...", ">^.", ".>."  -> id0 '>' at (0,1), id1 '^' at (1,1), id2 '>' at (1,0)
        private const string Tutorial = ".../>^./.>.";

        [Test]
        public void Parse_AssignsIdsTopRowFirst()
        {
            BoardState b = BoardState.Parse(Tutorial);
            Assert.AreEqual(3, b.Width);
            Assert.AreEqual(3, b.Height);
            Assert.AreEqual(3, b.ArrowCount);
            Assert.AreEqual(0, b.GetCell(0, 1));
            Assert.AreEqual(1, b.GetCell(1, 1));
            Assert.AreEqual(2, b.GetCell(1, 0));
        }

        [Test]
        public void ClearPath_Exits()
        {
            BoardState b = BoardState.Parse(Tutorial);
            MoveResult m = ArrowMovementSystem.Evaluate(b, 2, PuzzleRules.Baseline());
            Assert.AreEqual(MoveOutcome.Exited, m.Outcome);
        }

        [Test]
        public void BlockedPath_IsRejected_AndBoardUnchanged()
        {
            BoardState b = BoardState.Parse(Tutorial);
            string before = b.Key();
            MoveResult m = ArrowMovementSystem.Execute(b, 0, PuzzleRules.Baseline());
            Assert.AreEqual(MoveOutcome.Blocked, m.Outcome);
            Assert.AreEqual(1, m.Path.BlockerArrowId);
            Assert.AreEqual(before, b.Key());
        }

        [Test]
        public void Obstacle_BlocksArrow()
        {
            BoardState b = BoardState.Parse(">#.");
            Assert.AreEqual(MoveOutcome.Blocked, ArrowMovementSystem.Evaluate(b, 0, PuzzleRules.Baseline()).Outcome);
        }

        [Test]
        public void TappingEmptyOrRemovedArrow_IsInvalid()
        {
            BoardState b = BoardState.Parse(Tutorial);
            ArrowMovementSystem.Execute(b, 2, PuzzleRules.Baseline());
            Assert.AreEqual(MoveOutcome.Invalid, ArrowMovementSystem.Evaluate(b, 2, PuzzleRules.Baseline()).Outcome);
            Assert.AreEqual(MoveOutcome.Invalid, ArrowMovementSystem.Evaluate(b, 99, PuzzleRules.Baseline()).Outcome);
        }

        [Test]
        public void AllFourDirections_ExitWhenClear()
        {
            BoardState b = BoardState.Parse(".^./<.>/.v.");
            foreach (int id in new List<int>(b.ActiveArrowIds()))
                Assert.AreEqual(MoveOutcome.Exited, ArrowMovementSystem.Evaluate(b, id, PuzzleRules.Baseline()).Outcome, "arrow " + id);
        }

        [Test]
        public void SlideToBlocker_MovesUpToTheBlocker()
        {
            var rules = PuzzleRules.Baseline();
            rules.BlockedBehavior = BlockedMoveBehavior.SlideToBlocker;
            BoardState b = BoardState.Parse(">..#");
            MoveResult m = ArrowMovementSystem.Execute(b, 0, rules);
            Assert.AreEqual(MoveOutcome.Slid, m.Outcome);
            Assert.AreEqual(0, b.GetCell(2, 0));
        }
    }

    public class SessionTests
    {
        private static PuzzleSession Tutorial() => new PuzzleSession(LevelCatalog.Build(1), BoardState.Parse(LevelCatalog.TutorialLayouts[0]));

        [Test]
        public void Completion_WinsWithThreeStars_AtMinimumMoves()
        {
            PuzzleSession s = Tutorial();
            SessionStatus? finished = null;
            s.Finished += st => finished = st;
            s.Tap(2); s.Tap(1); s.Tap(0);
            Assert.AreEqual(SessionStatus.Won, s.Status);
            Assert.AreEqual(SessionStatus.Won, finished);
            Assert.AreEqual(3, s.Moves);
            Assert.AreEqual(3, s.Stars);
            Assert.AreEqual(1f, s.Progress, 1e-4);
        }

        [Test]
        public void BlockedTap_CountsAsMove_ButDoesNotChangeBoard()
        {
            PuzzleSession s = Tutorial();
            MoveResult m = s.Tap(0);
            Assert.AreEqual(MoveOutcome.Blocked, m.Outcome);
            Assert.AreEqual(1, s.Moves);
            Assert.AreEqual(1, s.Mistakes);
            Assert.AreEqual(3, s.Board.RemainingCount);
            Assert.IsFalse(s.CanUndo);
        }

        [Test]
        public void Undo_RestoresPreviousState()
        {
            PuzzleSession s = Tutorial();
            string start = s.Board.Key();
            s.Tap(2);
            Assert.AreEqual(2, s.Board.RemainingCount);
            UndoRecord r = s.Undo();
            Assert.IsNotNull(r);
            Assert.AreEqual(start, s.Board.Key());
            Assert.AreEqual(0, s.Moves);
            Assert.AreEqual(0, s.ArrowsCleared);
            Assert.IsNull(s.Undo());
        }

        [Test]
        public void Restart_RestoresOriginalLayout()
        {
            PuzzleSession s = Tutorial();
            string start = s.Board.Key();
            s.Tap(2); s.Tap(0); s.Tap(1);
            s.Restart();
            Assert.AreEqual(start, s.Board.Key());
            Assert.AreEqual(0, s.Moves);
            Assert.AreEqual(0, s.Mistakes);
            Assert.AreEqual(SessionStatus.Playing, s.Status);
            Assert.IsFalse(s.CanUndo);
        }

        [Test]
        public void Hint_PointsToAnExitingArrow()
        {
            PuzzleSession s = Tutorial();
            int id = s.RequestHint();
            Assert.AreNotEqual(-1, id);
            Assert.AreEqual(MoveOutcome.Exited, ArrowMovementSystem.Evaluate(s.Board, id, s.Rules).Outcome);
        }

        [Test]
        public void MoveLimit_FailsWhenExhausted()
        {
            LevelDefinition def = LevelCatalog.Build(1);
            def.MoveLimitSlack = 1; // limit = 3 + 1
            var s = new PuzzleSession(def, BoardState.Parse(LevelCatalog.TutorialLayouts[0]));
            Assert.AreEqual(4, s.MoveLimit);
            for (int i = 0; i < 4; i++) s.Tap(0); // always blocked
            Assert.AreEqual(SessionStatus.Failed, s.Status);
        }

        [Test]
        public void Stars_DropWithExtraMoves()
        {
            PuzzleSession s = Tutorial();
            // Tutorial: 3-star slack 1, 2-star slack 3.
            for (int i = 0; i < 3; i++) s.Tap(0);
            s.Tap(2); s.Tap(1); s.Tap(0);
            Assert.AreEqual(SessionStatus.Won, s.Status);
            Assert.AreEqual(6, s.Moves);
            Assert.AreEqual(2, s.Stars);
        }
    }

    public class GenerationTests
    {
        [Test]
        public void Generator_IsDeterministic()
        {
            var g = new GeneratorSettings { Width = 6, Height = 7, ArrowCount = 18, ObstacleCount = 2, Seed = 1234, MinDepth = 3 };
            string a = PuzzleGenerator.Generate(g).Board.Key();
            string b = PuzzleGenerator.Generate(g).Board.Key();
            Assert.AreEqual(a, b);
        }

        [Test]
        public void AllHundredLevels_AreValidAndSolvable()
        {
            var rules = PuzzleRules.Baseline();
            List<LevelDefinition> all = LevelCatalog.BuildAll();
            Assert.AreEqual(LevelCatalog.TotalLevels, all.Count);
            foreach (LevelDefinition def in all)
            {
                BoardState board = def.CreateBoard(rules);
                ValidationReport r = PuzzleValidator.Validate(board, rules);
                Assert.IsTrue(r.IsValid, $"Level {def.Number}: {r}");
            }
        }

        [Test]
        public void FirstTwentyLevels_SolvedByPlayingTheSolverSolution()
        {
            var rules = PuzzleRules.Baseline();
            for (int n = 1; n <= 20; n++)
            {
                LevelDefinition def = LevelCatalog.Build(n);
                var session = new PuzzleSession(def, def.CreateBoard(rules), rules);
                SolveResult sol = PuzzleSolver.Solve(session.Board, rules);
                Assert.IsTrue(sol.Solved, "level " + n);
                foreach (int id in sol.Solution)
                    Assert.AreEqual(MoveOutcome.Exited, session.Tap(id).Outcome, $"level {n} arrow {id}");
                Assert.AreEqual(SessionStatus.Won, session.Status, "level " + n);
                Assert.AreEqual(3, session.Stars, "level " + n);
            }
        }

        [Test]
        public void DifficultyRamps_ArrowCountGrows()
        {
            var rules = PuzzleRules.Baseline();
            int early = LevelCatalog.Build(5).CreateBoard(rules).ArrowCount;
            int late = LevelCatalog.Build(95).CreateBoard(rules).ArrowCount;
            Assert.Greater(late, early);
        }

        [Test]
        public void DailyChallenge_IsDeterministicPerDate()
        {
            var rules = PuzzleRules.Baseline();
            string a = LevelCatalog.BuildDaily(2026, 12, 17).CreateBoard(rules).Key();
            string b = LevelCatalog.BuildDaily(2026, 12, 17).CreateBoard(rules).Key();
            string c = LevelCatalog.BuildDaily(2026, 12, 18).CreateBoard(rules).Key();
            Assert.AreEqual(a, b);
            Assert.AreNotEqual(a, c);
        }
    }
}
