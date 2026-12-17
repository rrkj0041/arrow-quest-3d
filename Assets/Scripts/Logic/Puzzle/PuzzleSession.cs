using System;
using System.Collections.Generic;
using ArrowQuest.Progression;

namespace ArrowQuest.Puzzle
{
    public enum SessionStatus
    {
        Playing,
        Won,
        Failed
    }

    /// <summary>One entry of the undo history: the board before a valid move plus the move itself.</summary>
    public sealed class UndoRecord
    {
        public BoardState Before;
        public MoveResult Move;
        public int MovesBefore;
    }

    /// <summary>
    /// The rules-driven state of one attempt at a level: board, move counter, mistakes,
    /// undo history, win/fail detection and star rating. No Unity dependencies, so it is
    /// fully covered by EditMode tests; the Unity PuzzleManager only animates its results.
    /// </summary>
    public sealed class PuzzleSession
    {
        private readonly BoardState _initial;
        private readonly Stack<UndoRecord> _undo = new Stack<UndoRecord>();

        public LevelDefinition Level { get; }
        public PuzzleRules Rules { get; }
        public BoardState Board { get; private set; }
        public int Moves { get; private set; }
        public int Mistakes { get; private set; }
        public int ArrowsCleared { get; private set; }
        public int HintsUsed { get; private set; }
        public int UndosUsed { get; private set; }
        public int MinMoves { get; }
        public int MoveLimit { get; }
        public StarThresholds Thresholds { get; }
        public SessionStatus Status { get; private set; } = SessionStatus.Playing;
        public bool CanUndo => _undo.Count > 0 && Status == SessionStatus.Playing;
        public int MovesLeft => MoveLimit > 0 ? Math.Max(0, MoveLimit - Moves) : int.MaxValue;
        public float Progress => _initial.ArrowCount == 0 ? 1f : 1f - Board.RemainingCount / (float)_initial.ArrowCount;

        public event Action<MoveResult> MoveMade;
        public event Action<UndoRecord> MoveUndone;
        public event Action Restarted;
        public event Action<SessionStatus> Finished;

        public PuzzleSession(LevelDefinition level, BoardState board, PuzzleRules rules = null)
        {
            Level = level ?? throw new ArgumentNullException(nameof(level));
            Rules = rules ?? PuzzleRules.Baseline();
            _initial = board?.Clone() ?? throw new ArgumentNullException(nameof(board));
            Board = board.Clone();
            SolveResult solve = PuzzleSolver.Solve(_initial, Rules);
            if (!solve.Solved) throw new ArgumentException("Board is not solvable: " + level);
            MinMoves = solve.MinMoves;
            MoveLimit = level.MoveLimitFor(MinMoves);
            Thresholds = StarThresholds.For(level, MinMoves);
        }

        public BoardState InitialBoard => _initial.Clone();

        /// <summary>Player taps an arrow. Returns what happened (Invalid if not playing).</summary>
        public MoveResult Tap(int arrowId)
        {
            if (Status != SessionStatus.Playing) return new MoveResult { Outcome = MoveOutcome.Invalid, ArrowId = arrowId };
            MoveResult m = ArrowMovementSystem.Evaluate(Board, arrowId, Rules);
            switch (m.Outcome)
            {
                case MoveOutcome.Invalid:
                    return m;
                case MoveOutcome.Blocked:
                    Mistakes++;
                    if (Rules.BlockedTapCountsAsMove) Moves++;
                    break;
                default:
                    _undo.Push(new UndoRecord { Before = Board.Clone(), Move = m, MovesBefore = Moves });
                    ArrowMovementSystem.Apply(Board, m);
                    Moves++;
                    if (m.Outcome == MoveOutcome.Exited) ArrowsCleared++;
                    break;
            }
            MoveMade?.Invoke(m);
            EvaluateEnd();
            return m;
        }

        private void EvaluateEnd()
        {
            if (Board.IsCleared) Finish(SessionStatus.Won);
            else if (MoveLimit > 0 && Moves >= MoveLimit) Finish(SessionStatus.Failed);
            else if (Rules.MaxMistakes > 0 && Mistakes >= Rules.MaxMistakes) Finish(SessionStatus.Failed);
        }

        private void Finish(SessionStatus s)
        {
            Status = s;
            Finished?.Invoke(s);
        }

        /// <summary>Reverses the previous valid move. Wasted (blocked) taps stay counted unless the rules say otherwise.</summary>
        public UndoRecord Undo()
        {
            if (!CanUndo) return null;
            UndoRecord r = _undo.Pop();
            int wasted = Moves - r.MovesBefore - 1;
            Board = r.Before;
            Moves = Rules.UndoRestoresWastedMoves ? r.MovesBefore : r.MovesBefore + Math.Max(0, wasted);
            if (r.Move.Outcome == MoveOutcome.Exited) ArrowsCleared--;
            UndosUsed++;
            MoveUndone?.Invoke(r);
            return r;
        }

        /// <summary>Restores the original configuration and clears counters and history.</summary>
        public void Restart()
        {
            Board = _initial.Clone();
            Moves = 0;
            Mistakes = 0;
            ArrowsCleared = 0;
            HintsUsed = 0;
            UndosUsed = 0;
            _undo.Clear();
            Status = SessionStatus.Playing;
            Restarted?.Invoke();
        }

        /// <summary>A safe arrow to tap next, or -1. Counts as a used hint.</summary>
        public int RequestHint()
        {
            if (Status != SessionStatus.Playing) return -1;
            int id = PuzzleSolver.FindHint(Board, Rules);
            if (id >= 0) HintsUsed++;
            return id;
        }

        public int Stars => Status == SessionStatus.Won ? StarRatingManager.Calculate(Moves, Thresholds) : 0;
    }
}
