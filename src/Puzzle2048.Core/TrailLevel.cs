namespace Puzzle2048.Core;

/// <summary>
/// One hand-set board of the Puzzle Trail. Nothing on it is random: no tiles appear while playing, so a level is a
/// puzzle with a known best solution. <see cref="Par"/> is that best, proven by <see cref="TrailSolver"/>.
/// </summary>
/// <remarks>
/// Board notation, one string per row with cells separated by spaces:
/// <c>.</c> empty, <c>#</c> stone, <c>x</c> crate, <c>8</c> tile, <c>8*</c> frozen tile, <c>o</c> landing spot,
/// <c>8o</c> tile standing on the landing spot, <c>~</c> honey,
/// <c>^</c> <c>&gt;</c> <c>v</c> <c>&lt;</c> arrows.
/// </remarks>
public sealed class TrailLevel
{
    private readonly string[][] _cells;

    public TrailLevel(int number, string name, int par, int[] goals, string[] rows, string? tip = null)
    {
        Number = number;
        Name = name;
        Par = par;
        Goals = goals;
        Rows = rows;
        Tip = tip;
        Size = rows.Length;
        _cells = [.. rows.Select(r => r.Split(' ', StringSplitOptions.RemoveEmptyEntries))];
        if (_cells.Any(r => r.Length != Size))
            throw new ArgumentException($"Level {number} is not square");

        for (int y = 0; y < Size; y++)
        {
            for (int x = 0; x < Size; x++)
            {
                if (_cells[y][x].EndsWith('o'))
                    Spot = (x, y);
                else if (_cells[y][x] == "~")
                    Floor.AddHoney(y * Size + x);
                else if (ArrowFor(_cells[y][x]) is { } points)
                    Floor.AddArrow(y * Size + x, points);
            }
        }
    }

    public int Number { get; }
    public string Name { get; }

    /// <summary>The fewest swipes that solve the level.</summary>
    public int Par { get; }

    /// <summary>Tiles that must be on the board at the same time. With a landing spot, the first one must rest on it.</summary>
    public IReadOnlyList<int> Goals { get; }

    public IReadOnlyList<string> Rows { get; }

    /// <summary>One line shown the first time a new idea appears.</summary>
    public string? Tip { get; }

    public int Size { get; }

    public (int X, int Y)? Spot { get; }

    /// <summary>The honey and arrows of this level.</summary>
    public Floor Floor { get; } = new();

    private static Direction? ArrowFor(string cell) => cell switch
    {
        "^" => Direction.Up,
        ">" => Direction.Right,
        "v" => Direction.Down,
        "<" => Direction.Left,
        _ => null,
    };

    public int Chapter => (Number - 1) / TrailLevels.PerChapter;

    /// <summary>The goals in the order they are shown: the one that belongs on the star comes last, next to the word "star".</summary>
    public IReadOnlyList<int> ShownGoals => Spot is null ? Goals : [.. Goals.Skip(1), Goals[0]];

    public string GoalText => $"Make {string.Join(" and ", ShownGoals)}" + (Spot is null ? "" : " on the star");

    /// <summary>Three stars for the best solution, two for one close to it, one for any solution.</summary>
    public int Stars(int moves, bool usedHint) =>
        moves <= Par && !usedHint ? 3 : moves <= Par + Math.Max(2, Par / 3) ? 2 : 1;

    public void Load(GameBoard board)
    {
        board.Clear();
        board.Floor = Floor;
        for (int y = 0; y < Size; y++)
        {
            for (int x = 0; x < Size; x++)
            {
                string cell = _cells[y][x];
                if (cell == "#")
                    board.SetBlock(x, y, Block.Stone);
                else if (cell == "x")
                    board.SetBlock(x, y, Block.Crate);
                else if (int.TryParse(cell.TrimEnd('*', 'o'), out int value))
                    board.Place(x, y, value, frozen: cell.EndsWith('*'));
            }
        }
    }

    public bool IsSolved(GameBoard board)
    {
        if (Spot is { } spot && board[spot.X, spot.Y]?.Value != Goals[0])
            return false;
        return Goals.All(goal => board.Tiles.Any(t => t.Value == goal));
    }
}
