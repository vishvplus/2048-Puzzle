using Microsoft.Maui.Graphics;
using Puzzle2048.Core;
using static Puzzle2048.Rendering.Painter;

namespace Puzzle2048.Rendering;

/// <summary>
/// Draws the board and its tiles and animates slides, merges, new tiles and the opening reveal.
/// It has no dependency on the screen, so the same code runs in the app and in the preview tool.
/// </summary>
public sealed class BoardRenderer : IDrawable
{
    public const long SlideMilliseconds = 115;
    public const long PopMilliseconds = 180;
    public const long RevealMilliseconds = 420;

    private const float TileLip = 0.075f;

    private MoveResult? _move;
    private TileSlide[] _slides = [];
    private readonly HashSet<int> _mergedIds = [];
    private long _moveStart = -1_000_000;
    private long _revealStart = -1_000_000;

    /// <summary>The game to draw.</summary>
    public GameSession? Session { get; set; }

    /// <summary>Milliseconds clock. The preview tool replaces it to freeze time.</summary>
    public Func<long> Clock { get; set; } = () => Environment.TickCount64;

    /// <summary>The move currently animating, if any.</summary>
    public MoveResult? CurrentMove => _move;

    /// <summary>True while tiles are still moving, popping or revealing.</summary>
    public bool IsAnimating
    {
        get
        {
            long now = Clock();
            return (_move is not null && now - _moveStart < SlideMilliseconds + PopMilliseconds)
                || now - _revealStart < RevealMilliseconds + 300;
        }
    }

    public void BeginMove(MoveResult result)
    {
        _move = result;
        _moveStart = Clock();

        // Worked out once per move, not every frame: merging tiles slide underneath the others
        _slides = [.. result.Outcome.Slides.OrderBy(s => s.MergedIntoId is null ? 1 : 0)];
        _mergedIds.Clear();
        foreach (Tile merged in result.Outcome.Merged)
            _mergedIds.Add(merged.Id);
    }

    /// <summary>Pops all tiles in one after another, for a new or loaded game.</summary>
    public void BeginReveal()
    {
        _move = null;
        _revealStart = Clock();
    }

    /// <summary>Shows the board as it is, without any animation, after an undo.</summary>
    public void Settle()
    {
        _move = null;
        _revealStart = -1_000_000;
    }

    /// <summary>One tile on its own, for example in the goal.</summary>
    public static void DrawSingle(ICanvas canvas, RectF square, int value)
    {
        // A one-cell board whose cell is exactly this square
        float side = square.Width / (1f - 0.026f * 2f);
        DrawTile(canvas, new Geometry(new RectF(square.X - side * 0.026f, square.Y - side * 0.026f, side, side), 1), 0, 0, value, 1f, 0);
    }

    /// <summary>Draws the board as large as fits, at the top of the area.</summary>
    public void Draw(ICanvas canvas, RectF dirtyRect)
    {
        float side = Math.Min(dirtyRect.Width, dirtyRect.Height);
        DrawBoard(canvas, new RectF(dirtyRect.X + (dirtyRect.Width - side) / 2f, dirtyRect.Y, side, side));
    }

    /// <summary>Centre of a cell (fractional cells allowed) inside a board square.</summary>
    public static PointF CellCenter(RectF square, int size, float x, float y)
    {
        var g = new Geometry(square, size);
        return g.CellRect(x, y).Center;
    }

    /// <summary>Size of one cell in pixels for a board square.</summary>
    public static float CellSize(RectF square, int size) => new Geometry(square, size).Cell;

    public void DrawBoard(ICanvas canvas, RectF square)
    {
        int size = Session?.Size ?? 4;
        var g = new Geometry(square, size);

        if (Sprites.Enabled)
        {
            // The plate and its empty cells never change during a game
            float pad = g.Side * 0.09f;
            var key = new SpriteKey(Sprites.KindBoard, size, (int)MathF.Round(g.Side * Sprites.PixelScale), 0, 0, 0, 0, 0);
            if (!Sprites.TryGet(key, out Sprite sprite))
            {
                var local = new Geometry(new RectF(pad, pad, g.Side, g.Side), size);
                sprite = Sprites.Create(key, g.Side + pad * 2, g.Side + pad * 2, cv => DrawEmptyBoard(cv, local));
            }
            SizeF spriteSize = Sprites.SizeOf(sprite);
            sprite.Draw(canvas, new RectF(g.Left - pad, g.Top - pad, spriteSize.Width, spriteSize.Height), 1f);
        }
        else
        {
            DrawEmptyBoard(canvas, g);
        }

        if (Session is not null)
        {
            if (Session.Level is not null)
                DrawLevelPieces(canvas, g, Session);
            DrawTiles(canvas, g, Session);
        }

        DrawEndTint(canvas, g);
    }

    private static void DrawEmptyBoard(ICanvas canvas, Geometry g)
    {
        DrawPlate(canvas, g);
        for (int y = 0; y < g.Size; y++)
            for (int x = 0; x < g.Size; x++)
                DrawEmptyCell(canvas, g.CellRect(x, y), g.CellRadius);
    }

    private void DrawTiles(ICanvas canvas, Geometry g, GameSession session)
    {
        long now = Clock();
        long sinceMove = now - _moveStart;

        if (_move is not null && sinceMove < SlideMilliseconds)
        {
            // Every tile that was on the board slides toward its new place; merging pairs overlap
            float t = EaseOutCubic(sinceMove / (float)SlideMilliseconds);
            foreach (TileSlide slide in _slides)
                DrawTile(canvas, g, Lerp(slide.FromX, slide.ToX, t), Lerp(slide.FromY, slide.ToY, t), slide.Value, 1f, now, slide.Frozen);
            return;
        }

        float pop = _move is null ? 1f : Clamp01((sinceMove - SlideMilliseconds) / (float)PopMilliseconds);
        int index = 0;
        foreach (Tile tile in session.Board.Tiles)
        {
            float scale = 1f;
            if (_move is not null && pop < 1f)
            {
                if (_move.Spawned is { } spawned && spawned.Id == tile.Id)
                    scale = EaseOutBack(pop);
                else if (_mergedIds.Contains(tile.Id))
                    scale = 1f + 0.2f * MathF.Sin(MathF.PI * pop);
            }

            // Opening reveal: tiles pop in one after another
            long revealAt = _revealStart + index * 45L;
            float reveal = Clamp01((now - revealAt) / (float)RevealMilliseconds);
            if (reveal < 1f)
                scale *= EaseOutBack(reveal);

            DrawTile(canvas, g, tile.X, tile.Y, tile.Value, scale, now, tile.Frozen);
            index++;
        }
    }

    private static void DrawTile(ICanvas canvas, Geometry g, float cellX, float cellY, int value, float scale, long now, bool frozen = false)
    {
        if (scale <= 0.02f)
            return;

        RectF cell = g.CellRect(cellX, cellY);
        float w = cell.Width * scale;
        var rect = new RectF(cell.Center.X - w / 2f, cell.Center.Y - w / 2f, w, w);
        TileStyle style = Palette.ForValue(value);
        float radius = g.CellRadius * scale;

        // Big tiles glow, and the very biggest pulse
        if (value >= 128)
        {
            float strength = value >= 2048 ? 1f : value >= 1024 ? 0.8f : value >= 512 ? 0.6f : 0.4f;
            float pulse = value >= 1024 ? 0.75f + 0.25f * MathF.Sin(now * 0.005f) : 1f;
            for (int ring = 3; ring >= 1; ring--)
            {
                float grow = w * 0.045f * ring;
                Blob(canvas, rect.Inflate(grow, grow), radius + grow, style.Light.WithAlpha(0.13f * strength * pulse));
            }
        }

        RectF face;
        if (Sprites.Enabled)
        {
            // The candy face and its number come from one sprite per value and cell size
            float pad = cell.Width * 0.24f;
            var key = new SpriteKey(Sprites.KindTile, value, (int)MathF.Round(cell.Width * Sprites.PixelScale), frozen ? 1 : 0, 0, 0, 0, 0);
            if (!Sprites.TryGet(key, out Sprite sprite))
            {
                var local = new RectF(pad, pad, cell.Width, cell.Height);
                float cellRadius = g.CellRadius;
                sprite = Sprites.Create(key, cell.Width + pad * 2, cell.Height + pad * 2, cv => DrawTileFace(cv, local, cellRadius, value, style, frozen));
            }
            SizeF size = Sprites.SizeOf(sprite);
            sprite.Draw(canvas, Zoom(new RectF(cell.X - pad, cell.Y - pad, size.Width, size.Height), scale, cell.Center), 1f);
            face = Zoom(PanelFace(cell, TileLip), scale, cell.Center);
        }
        else
        {
            face = DrawTileFace(canvas, rect, radius, value, style, frozen);
        }

        // 2048 and up: twinkling sparkles
        if (value >= 2048)
        {
            for (int i = 0; i < 3; i++)
            {
                float phase = now * 0.004f + i * 2.1f;
                float a = MathF.Max(0f, MathF.Sin(phase));
                float sx = face.X + face.Width * (0.18f + 0.32f * i);
                float sy = face.Y + face.Height * (i == 1 ? 0.82f : 0.2f);
                Sparkle(canvas, sx, sy, face.Width * 0.09f * (0.6f + 0.4f * a), Colors.White.WithAlpha(0.9f * a));
            }
        }
    }

    private static RectF DrawTileFace(ICanvas canvas, RectF rect, float radius, int value, TileStyle style, bool frozen)
    {
        RectF face = CandyPanel(canvas, rect, radius, style.Light, style.Main, style.Edge, lipRatio: TileLip);

        string text = value.ToString(System.Globalization.CultureInfo.InvariantCulture);
        float fontSize = face.Height * text.Length switch { 1 => 0.47f, 2 => 0.44f, 3 => 0.36f, 4 => 0.29f, _ => 0.24f };
        if (style.Text == Palette.White)
        {
            GlyphFont.DrawStyled(canvas, text, face.Center.X, face.Center.Y, fontSize,
                Colors.White, Hex("#FFF4E0"), Darken(style.Edge, 0.35f), fontSize * 0.09f, Colors.Black.WithAlpha(0.22f));
        }
        else
        {
            GlyphFont.DrawStyled(canvas, text, face.Center.X, face.Center.Y, fontSize,
                Palette.Navy, Palette.Navy, null, 0, Colors.White.WithAlpha(0.55f));
        }
        if (frozen)
            DrawIce(canvas, rect, radius);
        return face;
    }

    // A block of ice around the tile: a cold tint, a thick frosted rim, icicles along the bottom and a hard glint
    private static void DrawIce(ICanvas canvas, RectF rect, float radius)
    {
        float s = rect.Width;
        FillRounded(canvas, rect, radius, Hex("#BFEFFF").WithAlpha(0.3f));
        float rim = s * 0.085f;
        canvas.StrokeColor = Hex("#E9FBFF").WithAlpha(0.95f);
        canvas.StrokeSize = rim;
        canvas.DrawRoundedRectangle(rect.Inflate(-rim / 2f, -rim / 2f), radius);
        canvas.StrokeColor = Hex("#7CCBEE");
        canvas.StrokeSize = MathF.Max(1f, s * 0.022f);
        canvas.DrawRoundedRectangle(rect, radius);

        canvas.FillColor = Hex("#E9FBFF");
        (float X, float W, float H)[] icicles = [(0.2f, 0.13f, 0.2f), (0.4f, 0.1f, 0.12f), (0.62f, 0.14f, 0.24f), (0.8f, 0.1f, 0.13f)];
        foreach (var (x, w, h) in icicles)
        {
            var path = new PathF();
            path.MoveTo(rect.X + s * (x - w / 2f), rect.Y + rim * 0.6f);
            path.LineTo(rect.X + s * (x + w / 2f), rect.Y + rim * 0.6f);
            path.LineTo(rect.X + s * x, rect.Y + rim * 0.6f + s * h);
            path.Close();
            canvas.FillPath(path);
        }

        canvas.StrokeColor = Colors.White.WithAlpha(0.85f);
        canvas.StrokeLineCap = LineCap.Round;
        canvas.StrokeSize = s * 0.045f;
        canvas.DrawLine(rect.X + s * 0.74f, rect.Bottom - s * 0.16f, rect.Right - s * 0.16f, rect.Bottom - s * 0.3f);
        canvas.StrokeSize = s * 0.03f;
        canvas.DrawLine(rect.X + s * 0.66f, rect.Bottom - s * 0.15f, rect.X + s * 0.7f, rect.Bottom - s * 0.19f);
    }

    // Honey, arrows, stones, crates and the landing star sit under the tiles
    private void DrawLevelPieces(ICanvas canvas, Geometry g, GameSession session)
    {
        long now = Clock();
        for (int y = 0; y < session.Size; y++)
            for (int x = 0; x < session.Size; x++)
            {
                int at = y * session.Size + x;
                if (session.Board.Floor.IsHoney(at))
                    DrawFloor(canvas, g, x, y, Sprites.KindHoney, 0, DrawHoneyVector);
                else if (session.Board.Floor.ArrowAt(at) is { } points)
                    DrawFloor(canvas, g, x, y, Sprites.KindArrow, (int)points, (cv, rect, radius) => DrawArrowVector(cv, rect, radius, points));
            }

        if (session.Level!.Spot is { } spot)
        {
            PointF c = g.CellRect(spot.X, spot.Y).Center;
            float beat = 1f + 0.05f * MathF.Sin(now * 0.004f);
            Star(canvas, c.X, c.Y + g.Cell * 0.03f, g.Cell * 0.36f * beat, Hex("#3E2F92"));
            Star(canvas, c.X, c.Y, g.Cell * 0.34f * beat, Hex("#FFD93D"));
            Star(canvas, c.X, c.Y + g.Cell * 0.01f, g.Cell * 0.2f * beat, Hex("#8A74E0"));
        }

        for (int y = 0; y < session.Size; y++)
            for (int x = 0; x < session.Size; x++)
                if (session.Board.BlockAt(x, y) is var block and not Block.None)
                    DrawBlock(canvas, g, x, y, block);

        // A crate that just broke stays whole until the tiles have met
        if (_move is not null && now - _moveStart < SlideMilliseconds)
            foreach ((int x, int y) in _move.Outcome.BrokenCrates)
                DrawBlock(canvas, g, x, y, Block.Crate);
    }

    private static void DrawBlock(ICanvas canvas, Geometry g, int x, int y, Block block)
    {
        RectF cell = g.CellRect(x, y);
        float radius = g.CellRadius;
        if (!Sprites.Enabled)
        {
            DrawBlockVector(canvas, cell, radius, block);
            return;
        }
        float pad = cell.Width * 0.24f;
        var key = new SpriteKey(Sprites.KindBlock, (int)block, (int)MathF.Round(cell.Width * Sprites.PixelScale), 0, 0, 0, 0, 0);
        if (!Sprites.TryGet(key, out Sprite sprite))
            sprite = Sprites.Create(key, cell.Width + pad * 2, cell.Height + pad * 2,
                cv => DrawBlockVector(cv, new RectF(pad, pad, cell.Width, cell.Height), radius, block));
        SizeF size = Sprites.SizeOf(sprite);
        sprite.Draw(canvas, new RectF(cell.X - pad, cell.Y - pad, size.Width, size.Height), 1f);
    }

    private static void DrawFloor(ICanvas canvas, Geometry g, int x, int y, int kind, int variant, Action<ICanvas, RectF, float> draw)
    {
        RectF cell = g.CellRect(x, y);
        float radius = g.CellRadius;
        if (!Sprites.Enabled)
        {
            draw(canvas, cell, radius);
            return;
        }
        float pad = cell.Width * 0.1f;
        var key = new SpriteKey(kind, variant, (int)MathF.Round(cell.Width * Sprites.PixelScale), 0, 0, 0, 0, 0);
        if (!Sprites.TryGet(key, out Sprite sprite))
            sprite = Sprites.Create(key, cell.Width + pad * 2, cell.Height + pad * 2,
                cv => draw(cv, new RectF(pad, pad, cell.Width, cell.Height), radius));
        SizeF size = Sprites.SizeOf(sprite);
        sprite.Draw(canvas, new RectF(cell.X - pad, cell.Y - pad, size.Width, size.Height), 1f);
    }

    // A floor plate with two chevrons painted on it, pointing the way tiles may go
    private static void DrawArrowVector(ICanvas canvas, RectF rect, float radius, Direction points)
    {
        float s = rect.Width, rim = s * 0.03f;
        FillRounded(canvas, rect.Inflate(rim, rim), radius + rim, Palette.ArrowRim);
        FillRounded(canvas, rect, radius, Palette.ArrowFloor);

        (float dx, float dy) = points switch
        {
            Direction.Up => (0f, -1f),
            Direction.Right => (1f, 0f),
            Direction.Down => (0f, 1f),
            _ => (-1f, 0f),
        };
        canvas.StrokeColor = Palette.ArrowMark;
        canvas.StrokeSize = s * 0.11f;
        canvas.StrokeLineCap = LineCap.Round;
        canvas.StrokeLineJoin = LineJoin.Round;
        foreach (float shift in (float[])[-0.03f, 0.23f])
        {
            // The tip, then two arms back from it
            float tipX = rect.Center.X + dx * s * shift, tipY = rect.Center.Y + dy * s * shift;
            float backX = tipX - dx * s * 0.19f, backY = tipY - dy * s * 0.19f, arm = s * 0.23f;
            var chevron = new PathF();
            chevron.MoveTo(backX - dy * arm, backY + dx * arm);
            chevron.LineTo(tipX, tipY);
            chevron.LineTo(backX + dy * arm, backY - dx * arm);
            canvas.DrawPath(chevron);
        }
    }

    // Part of the floor, so sunken like an empty cell: a pool of honey over seven combs.
    // A thin rim shows around a tile that stands on it.
    private static void DrawHoneyVector(ICanvas canvas, RectF rect, float radius)
    {
        float s = rect.Width, rim = s * 0.03f;
        FillRounded(canvas, rect.Inflate(rim, rim), radius + rim, Palette.HoneyMain);
        FillRounded(canvas, rect, radius, Palette.HoneyEdge);

        float comb = s * 0.165f, apart = comb * 1.86f;
        for (int i = 0; i < 7; i++)
        {
            float angle = i * MathF.PI / 3f, away = i == 6 ? 0f : apart;
            float cx = rect.Center.X + away * MathF.Cos(angle), cy = rect.Center.Y + away * MathF.Sin(angle);
            var hexagon = new PathF();
            for (int k = 0; k < 6; k++)
            {
                float corner = (k + 0.5f) * MathF.PI / 3f;
                float x = cx + comb * MathF.Cos(corner), y = cy + comb * MathF.Sin(corner);
                if (k == 0) hexagon.MoveTo(x, y);
                else hexagon.LineTo(x, y);
            }
            hexagon.Close();
            canvas.FillColor = i % 3 == 0 ? Palette.HoneyLight : Palette.HoneyMain;
            canvas.FillPath(hexagon);
        }
        canvas.StrokeColor = Colors.Black.WithAlpha(0.15f);
        canvas.StrokeSize = MathF.Max(1f, s * 0.03f);
        canvas.DrawRoundedRectangle(rect.Inflate(-s * 0.015f, -s * 0.015f), radius);
    }

    private static void DrawBlockVector(ICanvas canvas, RectF rect, float radius, Block block)
    {
        float s = rect.Width;
        if (block == Block.Stone)
        {
            // A worn boulder: rounder than a tile, no number, a few pits
            RectF body = rect.Inflate(-s * 0.03f, -s * 0.03f);
            RectF stone = CandyPanel(canvas, body, s * 0.34f, Palette.Stone.Light, Palette.Stone.Main, Palette.Stone.Edge, lipRatio: 0.12f);
            canvas.FillColor = Palette.Stone.Edge.WithAlpha(0.45f);
            foreach (var (x, y, r) in ((float, float, float)[])[(0.34f, 0.6f, 0.075f), (0.62f, 0.46f, 0.05f), (0.56f, 0.72f, 0.06f), (0.74f, 0.64f, 0.035f)])
                canvas.FillEllipse(stone.X + stone.Width * (x - r), stone.Y + stone.Height * (y - r * 0.8f), stone.Width * r * 2, stone.Height * r * 1.6f);
            return;
        }

        // A toffee-coloured parcel: two boards, tape down the middle and a corner label
        RectF face = CandyPanel(canvas, rect, radius * 0.7f, Palette.Crate.Light, Palette.Crate.Main, Palette.Crate.Edge, lipRatio: 0.1f);
        canvas.FillColor = Hex("#FFE9C4").WithAlpha(0.9f);
        canvas.FillRectangle(face.Center.X - s * 0.09f, face.Y + s * 0.015f, s * 0.18f, face.Height - s * 0.03f);
        canvas.StrokeColor = Palette.Crate.Edge.WithAlpha(0.55f);
        canvas.StrokeSize = MathF.Max(1f, s * 0.022f);
        canvas.DrawLine(face.X + s * 0.05f, face.Center.Y, face.Right - s * 0.05f, face.Center.Y);
        FillRounded(canvas, new RectF(face.Right - s * 0.34f, face.Bottom - s * 0.3f, s * 0.24f, s * 0.17f), s * 0.03f, Hex("#FFFDF6"));
        FillRounded(canvas, new RectF(face.Right - s * 0.305f, face.Bottom - s * 0.25f, s * 0.17f, s * 0.025f), s * 0.01f, Palette.Crate.Edge.WithAlpha(0.6f));
        FillRounded(canvas, new RectF(face.Right - s * 0.305f, face.Bottom - s * 0.2f, s * 0.11f, s * 0.025f), s * 0.01f, Palette.Crate.Edge.WithAlpha(0.6f));
    }

    private static void DrawEmptyCell(ICanvas canvas, RectF rect, float radius)
    {
        // Slightly sunken: darker top edge, lighter bottom
        FillRounded(canvas, rect, radius, Palette.EmptyCell);
        float stroke = MathF.Max(1f, rect.Height * 0.03f);
        canvas.StrokeColor = Colors.Black.WithAlpha(0.12f);
        canvas.StrokeSize = stroke;
        canvas.DrawRoundedRectangle(rect.Inflate(-stroke / 2f, -stroke / 2f), radius);
    }

    private static void DrawPlate(ICanvas canvas, Geometry g)
    {
        var rect = new RectF(g.Left, g.Top, g.Side, g.Side);
        float lip = g.Side * 0.014f;

        canvas.SaveState();
        canvas.SetShadow(new SizeF(0, g.Side * 0.02f), g.Side * 0.05f, Colors.Black.WithAlpha(0.32f));
        FillRounded(canvas, new RectF(rect.X, rect.Y + lip, rect.Width, rect.Height - lip), g.PlateRadius, Palette.BoardEdge);
        canvas.RestoreState();

        var face = new RectF(rect.X, rect.Y, rect.Width, rect.Height - lip);
        FillGradient(canvas, face, g.PlateRadius, Palette.BoardLight, Palette.BoardMain);
        float rim = MathF.Max(1.5f, g.Side * 0.006f);
        canvas.StrokeColor = Colors.White.WithAlpha(0.18f);
        canvas.StrokeSize = rim;
        canvas.DrawRoundedRectangle(face.Inflate(-rim, -rim), g.PlateRadius);
    }

    private void DrawEndTint(ICanvas canvas, Geometry g)
    {
        if (Session is null || Session.State == RunState.Playing)
            return;

        Color tint = Session.State == RunState.Lost ? Hex("#2B2D6E").WithAlpha(0.35f) : Hex("#FFE45C").WithAlpha(0.3f);
        FillRounded(canvas, new RectF(g.Left, g.Top, g.Side, g.Side), g.PlateRadius, tint);
    }

    /// <summary>Where the plate and the cells sit inside the board square.</summary>
    private readonly struct Geometry
    {
        public Geometry(RectF square, int size)
        {
            Left = square.X;
            Top = square.Y;
            Side = square.Width;
            Size = size;
            Gap = Side * 0.026f;
            Cell = (Side - Gap * (size + 1)) / size;
            PlateRadius = Side * 0.05f;
            CellRadius = Cell * 0.2f;
        }

        public float Left { get; }
        public float Top { get; }
        public float Side { get; }
        public int Size { get; }
        public float Gap { get; }
        public float Cell { get; }
        public float PlateRadius { get; }
        public float CellRadius { get; }

        public RectF CellRect(float x, float y) =>
            new(Left + Gap + x * (Cell + Gap), Top + Gap + y * (Cell + Gap), Cell, Cell);
    }
}
