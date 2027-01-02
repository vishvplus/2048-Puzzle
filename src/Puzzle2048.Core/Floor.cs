namespace Puzzle2048.Core;

/// <summary>
/// What lies on the floor of a Trail board and never changes: honey, and arrows that let tiles pass one way only.
/// One bit per cell, row by row.
/// </summary>
public sealed class Floor
{
    public static readonly Floor Plain = new();

    private readonly uint[] _arrows = new uint[4];

    public uint Honey { get; private set; }

    /// <summary>A tile that slides onto honey stops there. The next swipe can take it off again.</summary>
    public bool IsHoney(int cell) => (Honey >> cell & 1) != 0;

    /// <summary>The way an arrow points, or null for a cell without one.</summary>
    public Direction? ArrowAt(int cell)
    {
        for (int i = 0; i < 4; i++)
            if ((_arrows[i] >> cell & 1) != 0)
                return (Direction)i;
        return null;
    }

    /// <summary>True when a tile moving this way would enter the cell against its arrow. Leaving is always allowed.</summary>
    public bool Blocks(int cell, Direction moving) => (_arrows[(int)Opposite(moving)] >> cell & 1) != 0;

    public void AddHoney(int cell) => Honey |= 1u << cell;

    public void AddArrow(int cell, Direction points) => _arrows[(int)points] |= 1u << cell;

    private static Direction Opposite(Direction direction) => direction switch
    {
        Direction.Up => Direction.Down,
        Direction.Down => Direction.Up,
        Direction.Left => Direction.Right,
        _ => Direction.Left,
    };
}
