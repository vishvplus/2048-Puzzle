namespace Puzzle2048.Core;

/// <summary>The Puzzle Trail: thirty chapters of ten levels. The boards themselves are in TrailLevels.g.cs.</summary>
public static partial class TrailLevels
{
    public const int PerChapter = 10;

    public static int Count => All.Count;

    public static TrailLevel Get(int number) => All[number - 1];

    public static IReadOnlyList<string> Chapters { get; } =
    [
        "First Slides", "Stepping Stones", "Cold Snap", "Rock and Ice", "Soft Landing",
        "Special Delivery", "Strangers", "Tight Spaces", "Winter Post", "The Long Climb",
        "Second Wind", "Honey Pot", "Sweet and Solid", "Cold Company", "Right on the Spot",
        "Sticky Parcels", "Three at Once", "Frozen Honey", "Odds and Ends", "The High Road",
        "Fresh Air", "One Way", "Side Streets", "Cold Traffic", "Night Delivery",
        "Round the Bend", "Sticky Junction", "Rush Hour", "Lost and Found", "The Last Mile",
    ];
}
