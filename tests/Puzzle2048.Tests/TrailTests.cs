using Puzzle2048.Core;

namespace Puzzle2048.Tests;

public class TrailTests
{
    public static TheoryData<int> Numbers() => [.. Enumerable.Range(1, TrailLevels.Count)];

    private static TrailLevel Level(string board, params int[] goals) => new(1, "Test", 1, goals, board.Split('/'));

    private static GameSession Play(TrailLevel level) => new(GameMode.Trail, level: level);

    [Fact]
    public void ThereAreThreeHundredLevelsWithTheirOwnNamesAndBoards()
    {
        Assert.Equal(300, TrailLevels.Count);
        Assert.Equal(Enumerable.Range(1, 300), TrailLevels.All.Select(l => l.Number));
        Assert.Equal(300, TrailLevels.All.Select(l => l.Name).Distinct().Count());
        Assert.Equal(300, TrailLevels.All.Select(l => string.Join('/', l.Rows)).Distinct().Count());
        Assert.Equal(TrailLevels.Count, TrailLevels.Chapters.Count * TrailLevels.PerChapter);
    }

    [Theory]
    [MemberData(nameof(Numbers))]
    public void EveryLevelCanBeSolvedInExactlyItsPar(int number)
    {
        TrailLevel level = TrailLevels.Get(number);
        GameSession session = Play(level);
        var path = TrailSolver.Solve(session.Board, level);

        Assert.NotNull(path);
        Assert.Equal(level.Par, path.Count);
        // Played through the real game, not only the solver's fast copy of the rules
        foreach (Direction direction in path)
            Assert.NotNull(session.Move(direction));
        Assert.Equal(RunState.Won, session.State);
        Assert.Equal(3, level.Stars(session.Moves, session.HintUsed));
    }

    [Fact]
    public void TheSolverAndTheGameFollowTheSameRules()
    {
        var random = new Random(5);
        foreach (TrailLevel level in TrailLevels.All)
        {
            var board = new GameBoard(level.Size);
            level.Load(board);
            for (int i = 0; i < 60; i++)
            {
                byte[] cells = TrailSolver.Encode(board);
                Direction direction = (Direction)random.Next(4);
                bool moved = TrailSolver.Slide(cells, level.Size, direction, level.Floor);
                Assert.Equal(moved, board.Move(direction).Moved);
                Assert.Equal(cells, TrailSolver.Encode(board));
            }
        }
    }

    [Fact]
    public void StonesStopTiles()
    {
        GameSession session = Play(Level("2 . #/. . ./. . .", 4));
        session.Move(Direction.Right);
        Assert.Equal(2, session.Board[1, 0]!.Value);
    }

    [Fact]
    public void AFrozenTileWaitsAndThawsWhenJoined()
    {
        GameSession session = Play(Level("2 . 2*/. . ./. . .", 8));
        session.Move(Direction.Down);
        Assert.Equal(2, session.Board[2, 0]!.Value);
        session.Move(Direction.Up);
        session.Move(Direction.Right);
        Assert.Equal(4, session.Board[2, 0]!.Value);
        Assert.False(session.Board[2, 0]!.Frozen);
    }

    [Fact]
    public void AMergeBreaksTheCrateNextToIt()
    {
        GameSession session = Play(Level("2 2 ./x . x/. . .", 8));
        MoveResult result = session.Move(Direction.Left)!;
        Assert.Equal([(0, 1)], result.Outcome.BrokenCrates);
        Assert.Equal(Block.None, session.Board.BlockAt(0, 1));
        Assert.Equal(Block.Crate, session.Board.BlockAt(2, 1));
    }

    [Fact]
    public void ThreesDoNotJoinTwos()
    {
        GameSession session = Play(Level("2 3 3/. . ./. . .", 6));
        session.Move(Direction.Left);
        Assert.Equal([2, 6], session.Board.Tiles.Select(t => t.Value));
        Assert.Equal(RunState.Won, session.State);
    }

    [Fact]
    public void WithAStarTheGoalTileMustRestOnIt()
    {
        GameSession session = Play(Level("2 2 ./. . ./. . o", 4));
        session.Move(Direction.Right);
        Assert.Equal(RunState.Playing, session.State);
        session.Move(Direction.Down);
        Assert.Equal(RunState.Won, session.State);
    }

    [Fact]
    public void HoneyStopsATileUntilTheNextSwipe()
    {
        GameSession session = Play(Level("2 ~ . 2/. . . ./. . . ./. . . .", 4));
        session.Move(Direction.Right);
        Assert.Equal(2, session.Board[1, 0]!.Value);
        Assert.Equal(RunState.Playing, session.State);
        session.Move(Direction.Right);
        Assert.Equal(4, session.Board[3, 0]!.Value);
        Assert.Equal(RunState.Won, session.State);
    }

    [Fact]
    public void AnArrowLetsTilesInOneWayOnly()
    {
        GameSession session = Play(Level("2 > . ./. . . ./. . . ./. . . 2", 4));
        session.Move(Direction.Right);
        Assert.Equal(2, session.Board[3, 0]!.Value);
        session.Move(Direction.Left);
        Assert.Equal(2, session.Board[2, 0]!.Value);

        // A tile standing on an arrow cannot be joined against it either, but it may leave any way
        var board = new GameBoard(3) { Floor = new Floor() };
        board.Floor.AddArrow(1, Direction.Right);
        board.Place(1, 0, 2);
        board.Place(2, 0, 2);
        MoveOutcome outcome = board.Move(Direction.Left);
        Assert.Equal(0, outcome.MergeCount);
        Assert.Equal(2, board[0, 0]!.Value);
    }

    [Fact]
    public void TheGoalForTheStarIsNamedLast() =>
        Assert.Equal("Make 6 and 4 on the star", Level("2 2 ./3 3 ./. . o", 4, 6).GoalText);

    /// <summary>A hint solves the board on the phone while the player waits, so no board may have too many positions.</summary>
    [Theory]
    [MemberData(nameof(Numbers))]
    public void AHintNeverHasToSearchLong(int number)
    {
        TrailLevel level = TrailLevels.Get(number);
        Assert.NotNull(TrailSolver.Solve(Play(level).Board, level, maxStates: 60_000));
    }

    [Fact]
    public void UndoGoesAllTheWayBackAndBringsCratesBack()
    {
        TrailLevel level = Level("2 2 ./x . ./. . 8", 32);
        GameSession session = Play(level);
        byte[] start = TrailSolver.Encode(session.Board);
        session.Move(Direction.Left);
        session.Move(Direction.Down);
        session.Move(Direction.Right);
        while (session.CanUndo)
            Assert.True(session.Undo());
        Assert.Equal(0, session.Moves);
        Assert.Equal(start, TrailSolver.Encode(session.Board));
    }

    [Fact]
    public void HintsLeadToTheEndButCostTheThirdStar()
    {
        GameSession session = Play(TrailLevels.Get(40));
        while (session.State == RunState.Playing)
            session.Move(session.Hint()!.Value);
        Assert.Equal(TrailLevels.Get(40).Par, session.Moves);
        Assert.Equal(2, session.Level!.Stars(session.Moves, session.HintUsed));
        session.StartFresh();
        Assert.False(session.HintUsed);
    }

    [Fact]
    public void StarsOpenTheTrailAndSurviveTheCloud()
    {
        var phone = new ProgressStore(new MemoryStorage());
        Assert.Equal(1, phone.TrailCurrent);
        Assert.True(phone.IsTrailOpen(3));
        Assert.False(phone.IsTrailOpen(4));
        Assert.Equal(2, phone.RecordTrailStars(1, 2));
        Assert.Equal(0, phone.RecordTrailStars(1, 1));
        phone.RecordTrailStars(31, 3);
        phone.RecordTrailStars(100, 1);
        phone.RecordTrailStars(300, 2);

        var tablet = new ProgressStore(new MemoryStorage());
        tablet.RecordTrailStars(1, 3);
        tablet.RecordTrailStars(2, 1);
        Assert.True(tablet.MergeCloud(phone.ExportCloud()));
        Assert.Equal([3, 1, 0, 3, 1, 2], new[] { 1, 2, 3, 31, 100, 300 }.Select(tablet.TrailStars));
        Assert.Equal(10, tablet.TrailStarTotal);
        tablet.ResetProgress();
        Assert.Equal(0, tablet.TrailStarTotal);
    }
}
