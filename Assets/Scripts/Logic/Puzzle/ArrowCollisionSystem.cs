namespace ArrowQuest.Puzzle
{
    public enum BlockerKind
    {
        None,
        Arrow,
        Obstacle
    }

    /// <summary>Result of tracing an arrow's straight path toward the board edge.</summary>
    public struct PathTrace
    {
        /// <summary>True when nothing stands between the arrow and the edge.</summary>
        public bool Clear;
        /// <summary>Number of free cells in front of the arrow before the edge or the blocker.</summary>
        public int FreeCells;
        public BlockerKind Blocker;
        public int BlockerX;
        public int BlockerY;
        /// <summary>Id of the blocking arrow, or -1.</summary>
        public int BlockerArrowId;
    }

    /// <summary>
    /// Deterministic grid "collision" queries. Arrows move cell by cell along one axis, so
    /// collision is an exact grid scan (no physics engine, no floating point, no overlaps).
    /// </summary>
    public static class ArrowCollisionSystem
    {
        public static PathTrace Trace(BoardState board, int arrowId)
        {
            ArrowData a = board.GetArrow(arrowId);
            return Trace(board, a.X, a.Y, a.Direction);
        }

        /// <summary>Scans from the cell after (x, y) in direction d up to the edge.</summary>
        public static PathTrace Trace(BoardState board, int x, int y, ArrowDirection d)
        {
            int dx = d.Dx(), dy = d.Dy();
            int cx = x + dx, cy = y + dy;
            int free = 0;
            while (board.IsInside(cx, cy))
            {
                int cell = board.GetCell(cx, cy);
                if (cell != BoardState.Empty)
                {
                    return new PathTrace
                    {
                        Clear = false,
                        FreeCells = free,
                        Blocker = cell == BoardState.Obstacle ? BlockerKind.Obstacle : BlockerKind.Arrow,
                        BlockerX = cx,
                        BlockerY = cy,
                        BlockerArrowId = cell >= 0 ? cell : -1
                    };
                }
                free++;
                cx += dx;
                cy += dy;
            }
            return new PathTrace { Clear = true, FreeCells = free, Blocker = BlockerKind.None, BlockerArrowId = -1, BlockerX = cx, BlockerY = cy };
        }

        /// <summary>True when the arrow could exit right now.</summary>
        public static bool CanExit(BoardState board, int arrowId) => board.IsActive(arrowId) && Trace(board, arrowId).Clear;

        /// <summary>True when the straight path from (x, y) in direction d to the edge has no obstacle (arrows ignored).</summary>
        public static bool PathFreeOfObstacles(BoardState board, int x, int y, ArrowDirection d)
        {
            int dx = d.Dx(), dy = d.Dy();
            for (int cx = x + dx, cy = y + dy; board.IsInside(cx, cy); cx += dx, cy += dy)
                if (board.IsObstacle(cx, cy)) return false;
            return true;
        }
    }
}
