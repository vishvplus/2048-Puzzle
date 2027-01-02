using Microsoft.Maui.Graphics;
using Microsoft.Maui.Graphics.Skia;
using Puzzle2048.Core;
using Puzzle2048.Rendering;

/// <summary>Pictures of the Puzzle Trail: the map, single levels and contact sheets of all the boards.</summary>
internal static class TrailPreview
{
    public static HudState Hud(GameSession session) => new()
    {
        ModeChip = $"{session.Level!.Number}  {session.Level.Name.ToUpperInvariant()}",
        Score = session.Moves, ScoreLabel = "SWIPES", Best = session.Level.Par, BestLabel = "BEST POSSIBLE",
        GoalTiles = session.Level.ShownGoals, GoalOnStar = session.Level.Spot is not null, Tip = session.Level.Tip,
        ShowPowerUps = true, HintButton = true, CanUndo = session.CanUndo,
    };

    public static GameScene Scene(int number, Func<long> clock)
    {
        var session = new GameSession(GameMode.Trail, level: TrailLevels.Get(number));
        return new GameScene { Session = session, Hud = Hud(session), BackgroundColor = Color.FromArgb("#7FD3FF"), Clock = clock };
    }

    public static void Run(string outDir, Action<string, IDrawable> save)
    {
        long now = 20_000_000;
        save("10_trail_ice.png", Scene(27, () => now));
        save("11_trail_star.png", Scene(86, () => now));
        GameScene hint = Scene(71, () => now);
        hint.ShowHint(Direction.Right);
        now += 520;
        save("12_trail_hint.png", hint);

        var progress = new ProgressStore(new MemoryStorage());
        var random = new Random(6);
        for (int level = 1; level <= 23; level++)
            progress.RecordTrailStars(level, random.Next(10) < 6 ? 3 : random.Next(1, 3));
        save("13_trail_map.png", new TrailScene { Progress = progress, Clock = () => now });
        save("14_trail_map_new.png", new TrailScene { Progress = new ProgressStore(new MemoryStorage()), Clock = () => now });

        save("15_trail_first.png", Scene(1, () => now));
        GameScene done = Scene(50, () => now);
        while (done.Session!.Hint() is { } step)
            done.Session.Move(step);
        done.Hud = Hud(done.Session);
        done.ShowResult(new ResultCard { Title = "Perfect!", Stars = 3, Celebrate = true, Lines = ["11 swipes", "It can't be done in fewer"], Primary = "Next level", Secondary = "Play again", Tertiary = "Trail" });
        now += 1400;
        save("16_trail_done.png", done);

        save("17_trail_honey.png", Scene(111, () => now));
        GameScene stuck = Scene(114, () => now);
        stuck.Session!.Move(Direction.Left);
        save("21_trail_on_honey.png", stuck);
        save("18_trail_three_goals.png", Scene(170, () => now));
        save("19_trail_last.png", Scene(TrailLevels.Count, () => now));
        save("22_trail_arrow.png", Scene(211, () => now));
        GameScene onArrow = Scene(217, () => now);
        onArrow.Session!.Move(Direction.Up);
        save("23_trail_on_arrow.png", onArrow);
        for (int level = 24; level <= 235; level++)
            progress.RecordTrailStars(level, random.Next(1, 4));
        save("20_trail_map_second.png", new TrailScene { Progress = progress, Clock = () => now });

        // The slowest hint anywhere: every position of every best solution
        double slowest = 0;
        foreach (TrailLevel level in TrailLevels.All)
        {
            var session = new GameSession(GameMode.Trail, level: level);
            while (session.State == RunState.Playing)
            {
                var watch = System.Diagnostics.Stopwatch.StartNew();
                Direction next = session.Hint()!.Value;
                slowest = Math.Max(slowest, watch.Elapsed.TotalMilliseconds);
                session.Move(next);
            }
        }
        Console.WriteLine($"slowest hint {slowest:F1} ms");

        const int Side = 250, Gap = 14, Text = 30;
        for (int page = 0; page < TrailLevels.Count / 25; page++)
        {
            var context = new SkiaBitmapExportContext(5 * (Side + Gap) + Gap, 5 * (Side + Gap + Text) + Gap, 1f);
            context.Canvas.FillColor = Color.FromArgb("#A9DDFF");
            context.Canvas.FillRectangle(0, 0, context.Width, context.Height);
            for (int i = 0; i < 25; i++)
            {
                int number = page * 25 + i + 1;
                float x = Gap + i % 5 * (Side + Gap), y = Gap + i / 5 * (Side + Gap + Text);
                TrailLevel level = TrailLevels.Get(number);
                Scene(number, () => now).Board.DrawBoard(context.Canvas, new RectF(x, y + Text, Side, Side));
                string label = $"{number} {level.Name}: {level.GoalText} in {level.Par}";
                GlyphFont.DrawCentered(context.Canvas, label, x + Side / 2f, y + Text / 2f, GlyphFont.Fit(label, 11f, Side), Palette.Navy);
            }
            context.WriteToFile(Path.Combine(outDir, $"levels_{page + 1}.png"));
        }
    }
}
