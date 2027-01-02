namespace Puzzle2048.Core;

/// <summary>
/// Finds the shortest solution of a Trail board by trying every swipe, breadth first. It proves each level's par and
/// powers the Hint button. Boards hold at most 25 cells and no new tiles appear, so the search stays small.
/// </summary>
public static class TrailSolver
{
    private const byte Stone = 100, Crate = 101, FrozenBit = 64;

    /// <summary>The shortest list of swipes from this position, or null when it can no longer be solved.</summary>
    public static IReadOnlyList<Direction>? Solve(GameBoard board, TrailLevel level, int maxStates = 400_000)
    {
        byte[] start = Encode(board);
        if (IsSolved(start, level))
            return [];

        var seen = new Dictionary<UInt128, (UInt128 Parent, Direction Move)> { [Key(start)] = default };
        var queue = new Queue<byte[]>();
        queue.Enqueue(start);
        while (queue.Count > 0 && seen.Count < maxStates)
        {
            byte[] state = queue.Dequeue();
            UInt128 key = Key(state);
            foreach (Direction direction in Directions)
            {
                byte[] next = (byte[])state.Clone();
                if (!Slide(next, board.Size, direction, level.Honey))
                    continue;
                UInt128 nextKey = Key(next);
                if (!seen.TryAdd(nextKey, (key, direction)))
                    continue;
                if (IsSolved(next, level))
                    return Path(seen, nextKey, Key(start));
                queue.Enqueue(next);
            }
        }
        return null;
    }

    public static readonly Direction[] Directions = [Direction.Up, Direction.Right, Direction.Down, Direction.Left];

    private static List<Direction> Path(Dictionary<UInt128, (UInt128 Parent, Direction Move)> seen, UInt128 key, UInt128 start)
    {
        var path = new List<Direction>();
        for (; key != start; key = seen[key].Parent)
            path.Add(seen[key].Move);
        path.Reverse();
        return path;
    }

    // A cell is one byte. Tiles 2, 4, 8 are 1, 2, 3 and tiles 3, 6, 12 are 17, 18, 19, so merging always adds one.
    public static byte[] Encode(GameBoard board)
    {
        var cells = new byte[board.Size * board.Size];
        for (int y = 0; y < board.Size; y++)
            for (int x = 0; x < board.Size; x++)
                cells[y * board.Size + x] = board.BlockAt(x, y) switch
                {
                    Block.Stone => Stone,
                    Block.Crate => Crate,
                    _ => board[x, y] is { } tile ? (byte)(Code(tile.Value) | (tile.Frozen ? FrozenBit : 0)) : (byte)0,
                };
        return cells;
    }

    private static byte Code(int value) =>
        value % 3 == 0 ? (byte)(17 + int.Log2(value / 3)) : (byte)int.Log2(value);

    public static bool IsSolved(byte[] cells, TrailLevel level)
    {
        if (level.Spot is { } spot && (cells[spot.Y * level.Size + spot.X] & ~FrozenBit) != Code(level.Goals[0]))
            return false;
        foreach (int goal in level.Goals)
        {
            byte code = Code(goal);
            bool found = false;
            foreach (byte cell in cells)
                found |= cell < Stone && (cell & ~FrozenBit) == code;
            if (!found)
                return false;
        }
        return true;
    }

    /// <summary>The same rules as <see cref="GameBoard.Move"/>, on bytes, for speed. A test keeps the two in step.</summary>
    /// <param name="honey">One bit per cell that has honey on its floor.</param>
    public static bool Slide(byte[] cells, int size, Direction direction, uint honey = 0)
    {
        bool moved = false;
        Span<int> merges = stackalloc int[size * size];
        int mergeCount = 0;
        int step = direction switch { Direction.Up => -size, Direction.Down => size, Direction.Right => 1, _ => -1 };
        bool vertical = direction is Direction.Up or Direction.Down;
        for (int line = 0; line < size; line++)
        {
            int blockedMerge = -1;
            for (int k = 0; k < size; k++)
            {
                int along = direction is Direction.Up or Direction.Left ? k : size - 1 - k;
                int from = vertical ? along * size + line : line * size + along;
                byte cell = cells[from];
                if (cell == 0 || cell >= FrozenBit)
                    continue;

                int to = from, left = k;
                bool stuck = false;
                while (!stuck && left > 0 && cells[to + step] == 0)
                {
                    to += step;
                    left--;
                    stuck = (honey >> to & 1) != 0;
                }
                if (!stuck && left > 0 && to + step != blockedMerge && cells[to + step] < Stone && (cells[to + step] & ~FrozenBit) == cell)
                {
                    cells[from] = 0;
                    cells[to + step] = (byte)(cell + 1);
                    blockedMerge = to + step;
                    merges[mergeCount++] = blockedMerge;
                    moved = true;
                }
                else if (to != from)
                {
                    cells[from] = 0;
                    cells[to] = cell;
                    moved = true;
                }
            }
        }

        for (int i = 0; i < mergeCount; i++)
        {
            int at = merges[i], x = at % size, y = at / size;
            if (x > 0 && cells[at - 1] == Crate) cells[at - 1] = 0;
            if (x < size - 1 && cells[at + 1] == Crate) cells[at + 1] = 0;
            if (y > 0 && cells[at - size] == Crate) cells[at - size] = 0;
            if (y < size - 1 && cells[at + size] == Crate) cells[at + size] = 0;
        }
        return moved;
    }

    // 5 bits a cell: 0 empty, 1-11 and 12-17 tiles, then their frozen forms share a second mask, blocks never collide
    public static UInt128 Key(byte[] cells)
    {
        UInt128 key = 0;
        foreach (byte cell in cells)
        {
            uint code = cell switch
            {
                0 => 0,
                Stone => 1,
                Crate => 2,
                < 17 => cell + 2u,                       // 3-12: tiles 2 to 1024
                < FrozenBit => (uint)(cell - 17 + 13),    // 13-18: tiles 3 to 96
                < FrozenBit + 17 => (uint)(cell - FrozenBit + 18), // 19-28: frozen 2 to 1024
                _ => (uint)(cell - FrozenBit - 17 + 29),  // 29-31: frozen 3 to 12
            };
            key = (key << 5) | code;
        }
        return key;
    }
}
