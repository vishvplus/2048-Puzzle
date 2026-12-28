namespace Puzzle2048.Core;

/// <summary>A numbered tile. The Id stays the same while the tile slides, so animations can follow it.</summary>
public sealed class Tile
{
    public Tile(int id, int value, int x, int y, bool frozen = false)
    {
        Frozen = frozen;
        Id = id;
        Value = value;
        X = x;
        Y = y;
    }

    public int Id { get; }
    public int Value { get; }
    public int X { get; internal set; }
    public int Y { get; internal set; }

    /// <summary>Trail only: a frozen tile stays put until an equal tile slides into it.</summary>
    public bool Frozen { get; }

    public override string ToString() => $"#{Id} {Value} at ({X},{Y})";
}
