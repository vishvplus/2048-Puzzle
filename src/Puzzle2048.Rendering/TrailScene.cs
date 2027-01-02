using Microsoft.Maui.Graphics;
using Puzzle2048.Core;
using static Puzzle2048.Rendering.Painter;

namespace Puzzle2048.Rendering;

/// <summary>
/// The Puzzle Trail map: three hundred levels on a winding path that climbs from the bottom, in thirty coloured chapters.
/// It scrolls itself (drag, fling, stop at the ends) and only draws what is on screen.
/// </summary>
public sealed class TrailScene : IDrawable
{
    private static readonly (string Light, string Main, string Edge, string Sky)[] Looks =
    [
        ("#FFD38A", "#FF9A3D", "#C9681A", "#8FD8FF"),
        ("#C9BEF2", "#8E80D0", "#5B4E9C", "#B9C4FF"),
        ("#A6ECFF", "#45BDEB", "#2286B4", "#BDF0FF"),
        ("#9AB6FF", "#5C7DF0", "#3A53B8", "#A9C6FF"),
        ("#FFE96F", "#FFC21F", "#CC9200", "#FFE9B0"),
        ("#F2C48F", "#D68F4B", "#94602B", "#FFD9B0"),
        ("#B8EE7C", "#6CCB3E", "#458F1F", "#C5F5C0"),
        ("#FF9BC8", "#FF5C9A", "#C93571", "#FFCDE2"),
        ("#D3A9FF", "#A260FF", "#7238C8", "#DCC8FF"),
        ("#FF9A8F", "#F2524A", "#B52E28", "#FFC4B0"),
        ("#8FF0DC", "#2CC7B0", "#16877A", "#B5F2EA"),
        ("#FFDC73", "#F5A81C", "#AD6C08", "#FFEBB8"),
        ("#E9C7A4", "#B9805A", "#7C4E31", "#F7DEC4"),
        ("#A9D8FF", "#4B9BE8", "#2A66A8", "#C4E4FF"),
        ("#FFC2E8", "#EE62BE", "#A93384", "#FFD6EF"),
        ("#FFB98A", "#EE7A3A", "#A84A17", "#FFDCC2"),
        ("#D6F07F", "#96C72B", "#638A12", "#E4F5B8"),
        ("#C4CCFF", "#7C86E8", "#4A52A8", "#D3DAFF"),
        ("#F7A6C4", "#D14B86", "#8E2856", "#F7C9DC"),
        ("#FFE28A", "#F2B705", "#A87A00", "#CFE0FF"),
        ("#A5F0B8", "#3FC46A", "#248245", "#D2F7E0"),
        ("#8FE3FF", "#22A7D9", "#13698C", "#BFEFFF"),
        ("#D0CFE0", "#8B89AC", "#565478", "#DFE0EE"),
        ("#B5E4F5", "#5FB0D0", "#35708A", "#DDF4FB"),
        ("#9C9BE0", "#4F4CA8", "#2E2B70", "#B9BBEE"),
        ("#FFCB9A", "#F0883E", "#A4561B", "#FFE6CF"),
        ("#F5D98A", "#C99A2B", "#84610F", "#F8EBC2"),
        ("#FFA3A3", "#E8484F", "#9C2429", "#FFD3D0"),
        ("#D9B8F5", "#9A62D0", "#623690", "#E8D8FA"),
        ("#FFF0A0", "#FFC61A", "#B38200", "#FFD9E8"),
    ];

    private readonly List<(PointF Center, float Radius, int Level)> _nodes = [];
    private RectF _back;
    private float _viewHeight;
    private float _unit = 1f;
    private float _scroll = float.NaN;
    private float _velocity;
    private bool _dragging;
    private long _lastFrame;
    private int _shakeLevel;
    private long _shakeStart = -1_000_000;

    public ProgressStore? Progress { get; set; }

    public Func<long> Clock { get; set; } = () => Environment.TickCount64;

    /// <summary>True while the map is moving, so the page keeps drawing at full speed.</summary>
    public bool IsMoving => _dragging || MathF.Abs(_velocity) > 0.01f || Clock() - _shakeStart < 400;

    /// <summary>The level or button under the finger, held down.</summary>
    public int HeldLevel { get; set; }

    public bool BackHeld { get; set; }

    // ------------------------------------------------------------------ scrolling

    /// <summary>Puts a level in the middle of the screen the next time the map is drawn.</summary>
    public void CenterOn(int level)
    {
        _centerOn = level;
        _velocity = 0;
    }

    private int _centerOn;

    public void BeginDrag()
    {
        _dragging = true;
        _velocity = 0;
    }

    public void Drag(float dy) => _scroll += dy;

    /// <param name="velocity">Speed of the finger in units per millisecond.</param>
    public void EndDrag(float velocity)
    {
        _dragging = false;
        _velocity = Math.Clamp(velocity, -6f, 6f);
    }

    /// <summary>A small shake of the head for a level that is still locked.</summary>
    public void Refuse(int level)
    {
        _shakeLevel = level;
        _shakeStart = Clock();
    }

    public int LevelAt(PointF p)
    {
        foreach ((PointF center, float radius, int level) in _nodes)
            if (center.Distance(p) <= radius * 1.15f)
                return level;
        return 0;
    }

    public bool IsBack(PointF p) => _back.Contains(p);

    private void Step(long now, float maxScroll)
    {
        float dt = _lastFrame == 0 ? 0 : Math.Clamp(now - _lastFrame, 0, 50);
        _lastFrame = now;
        if (!_dragging)
        {
            _scroll += _velocity * dt;
            _velocity *= MathF.Pow(0.9965f, dt);
            if (MathF.Abs(_velocity) < 0.01f)
                _velocity = 0;
        }
        if (_scroll < 0 || _scroll > maxScroll)
        {
            _scroll = Math.Clamp(_scroll, 0, maxScroll);
            _velocity = 0;
        }
    }

    // ------------------------------------------------------------------ layout, in units from the bottom of the trail

    private const float NodeGap = 19f, ChapterGap = 30f, BottomSpace = 24f, TopSpace = 48f;

    private static float LevelY(int level) => BottomSpace + ChapterGap * ((level - 1) / 10 + 1) + NodeGap * (level - 1);

    private static float LevelX(int level) => 50f + 29f * MathF.Sin((level - 1) * 0.86f + (level - 1) / 10 * 0.7f);

    private static float BannerY(int chapter) => LevelY(chapter * 10 + 1) - ChapterGap * 0.62f;

    // ------------------------------------------------------------------ drawing

    public void Draw(ICanvas canvas, RectF rect)
    {
        long now = Clock();
        ProgressStore? progress = Progress;
        if (progress is null)
            return;

        // The same phone-shaped column as the game on wide screens
        float column = MathF.Min(rect.Width, rect.Height / 1.6f);
        float u = _unit = column / 100f;
        float left = rect.Center.X - column / 2f;
        _viewHeight = rect.Height;
        float total = (LevelY(TrailLevels.Count) + TopSpace) * u;
        float maxScroll = MathF.Max(0, total - _viewHeight);
        if (_centerOn > 0 || float.IsNaN(_scroll))
        {
            _scroll = Math.Clamp(LevelY(_centerOn > 0 ? _centerOn : progress.TrailCurrent) * u - _viewHeight * 0.45f, 0, maxScroll);
            _centerOn = 0;
        }
        Step(now, maxScroll);

        float ScreenY(float units) => rect.Bottom - (units * u - _scroll);

        // The sky changes softly from chapter to chapter, in steps so it can come from a few cached gradients
        float middle = (_scroll + _viewHeight / 2f) / u;
        float place = Math.Clamp((middle - BottomSpace - ChapterGap) / (ChapterGap + NodeGap * 10f), 0f, Looks.Length - 1.001f);
        float blend = MathF.Round(Clamp01((place - MathF.Floor(place) - 0.75f) * 4f) * 12f) / 12f;
        Color sky = Mix(Hex(Looks[(int)place].Sky), Hex(Looks[(int)place + 1].Sky), blend);
        Backdrop.Paint(canvas, rect, sky, now / 1000f);

        int current = progress.TrailCurrent;

        // Stepping dots between the levels
        for (int level = 1; level < TrailLevels.Count; level++)
        {
            float y0 = LevelY(level), y1 = LevelY(level + 1);
            if (ScreenY(y0) < rect.Y - 20 * u || ScreenY(y1) > rect.Bottom + 20 * u)
                continue;
            int dots = (level % 10 == 0) ? 8 : 5;
            for (int i = 1; i <= dots; i++)
            {
                float t = i / (dots + 1f);
                float x = left + u * (LevelX(level) + (LevelX(level + 1) - LevelX(level)) * (0.5f - 0.5f * MathF.Cos(MathF.PI * t)));
                float y = ScreenY(y0 + (y1 - y0) * t);
                float r = u * 1.25f;
                Blob(canvas, new RectF(x - r, y - r + u * 0.35f, r * 2, r * 2), r, Palette.Navy.WithAlpha(0.16f));
                Blob(canvas, new RectF(x - r, y - r, r * 2, r * 2), r, Colors.White.WithAlpha(level < current ? 0.95f : 0.5f));
            }
        }

        for (int chapter = 0; chapter < TrailLevels.Chapters.Count; chapter++)
        {
            float y = ScreenY(BannerY(chapter));
            if (y > rect.Y - 20 * u && y < rect.Bottom + 20 * u)
                DrawBanner(canvas, progress, chapter, new RectF(left + 14 * u, y - 7 * u, 72 * u, 14 * u), u);
        }

        _nodes.Clear();
        for (int level = 1; level <= TrailLevels.Count; level++)
        {
            float y = ScreenY(LevelY(level));
            if (y > rect.Y - 14 * u && y < rect.Bottom + 14 * u)
                DrawNode(canvas, progress, level, current, new PointF(left + LevelX(level) * u, y), u, now);
        }

        DrawHeader(canvas, progress, rect, left, u);
    }

    private static void DrawBanner(ICanvas canvas, ProgressStore progress, int chapter, RectF rect, float u)
    {
        var look = Looks[chapter];
        RectF face = CandyPanel(canvas, rect, 5 * u, Hex(look.Light), Hex(look.Main), Hex(look.Edge), lipRatio: 0.12f);
        string name = TrailLevels.Chapters[chapter].ToUpperInvariant();
        Color outline = Darken(Hex(look.Edge), 0.35f);
        float size = GlyphFont.Fit(name, 4.3f * u, face.Width - 8 * u);
        GlyphFont.DrawStyled(canvas, name, face.Center.X, face.Y + face.Height * 0.36f, size, Colors.White, Hex("#FFF6E6"), outline, size * 0.13f, null);

        int stars = Enumerable.Range(chapter * 10 + 1, 10).Sum(progress.TrailStars);
        string text = $"{stars}/30";
        float small = 2.7f * u, width = GlyphFont.Measure(text, small);
        float x = face.Center.X - (width + 4.4f * u) / 2f, line = face.Y + face.Height * 0.79f;
        Star(canvas, x + 1.7f * u, line, 1.9f * u, Hex("#FFF2A8"));
        GlyphFont.DrawStyled(canvas, text, x + 4.4f * u + width / 2f, line, small, Colors.White, Colors.White, outline, small * 0.14f, null);
    }

    private void DrawNode(ICanvas canvas, ProgressStore progress, int level, int current, PointF center, float u, long now)
    {
        var look = Looks[(level - 1) / 10];
        int stars = progress.TrailStars(level);
        bool open = progress.IsTrailOpen(level), isCurrent = level == current && stars == 0, finale = level % 10 == 0;
        float radius = (finale ? 8.6f : 7.2f) * u;

        float shake = (now - _shakeStart) / 400f;
        if (level == _shakeLevel && shake is >= 0 and < 1)
            center = center.Offset(MathF.Sin(shake * MathF.PI * 6f) * u * (1f - shake) * 1.8f, 0);

        if (isCurrent)
        {
            center = center.Offset(0, -MathF.Abs(MathF.Sin(now * 0.0035f)) * 1.4f * u);
            radius *= 1.18f;
            float glow = 0.5f + 0.5f * MathF.Sin(now * 0.004f);
            for (int ring = 3; ring >= 1; ring--)
            {
                float r = radius + ring * (1.1f + 0.5f * glow) * u;
                Blob(canvas, new RectF(center.X - r, center.Y - r, r * 2, r * 2), r, Colors.White.WithAlpha(0.22f));
            }
        }

        // Solved levels wear their chapter's colour, open ones are white, locked ones fade into the sky
        (Color light, Color main, Color edge) = stars > 0 || isCurrent
            ? (Hex(look.Light), Hex(look.Main), Hex(look.Edge))
            : open ? (Colors.White, Hex("#EDE6FF"), Hex("#B9A9EC")) : (Hex("#D9D3F2"), Hex("#B4ABDD"), Hex("#8B80BF"));
        var rect = new RectF(center.X - radius, center.Y - radius, radius * 2, radius * 2);
        RectF face = CandyPanel(canvas, rect, radius, light, main, edge, HeldLevel == level, lipRatio: 0.12f, alpha: open ? 1f : 0.75f);

        string number = level.ToString(System.Globalization.CultureInfo.InvariantCulture);
        float size = radius * (number.Length == 3 ? 0.56f : 0.74f);
        if (stars > 0 || isCurrent)
            GlyphFont.DrawStyled(canvas, number, face.Center.X, face.Center.Y, size, Colors.White, Hex("#FFF6E6"), Darken(edge, 0.35f), size * 0.14f, null);
        else
            GlyphFont.DrawCentered(canvas, number, face.Center.X, face.Center.Y, size, open ? Hex("#6B5AA6") : Colors.White.WithAlpha(0.85f));

        if (stars > 0)
        {
            for (int i = 0; i < 3; i++)
            {
                float x = center.X + (i - 1) * 4.5f * u, y = center.Y + radius + (i == 1 ? 0.9f : 0f) * u;
                Star(canvas, x, y + 0.4f * u, 2.9f * u, Palette.Navy.WithAlpha(0.45f));
                Star(canvas, x, y, 2.5f * u, i < stars ? Hex("#FFD93D") : Hex("#CFC6EE"));
            }
        }
        _nodes.Add((center, radius, level));
    }

    private void DrawHeader(ICanvas canvas, ProgressStore progress, RectF rect, float left, float u)
    {
        _back = new RectF(left + 4.5f * u, rect.Y + 3 * u, 13 * u, 13 * u);
        RectF face = CandyPanel(canvas, _back, _back.Width / 2f, Hex("#FF8CC4"), Hex("#FF4F9A"), Hex("#C42872"), BackHeld, lipRatio: 0.1f);
        float inset = face.Width * 0.24f;
        Icons.Draw(canvas, IconKind.Back, face.Inflate(-inset, -inset), Colors.White);

        var title = new RectF(left + 21 * u, rect.Y + 3.4f * u, 48 * u, 11.5f * u);
        CandyPanel(canvas, title, title.Height / 2f, Hex("#7C6BD8"), Hex("#5A49B4"), Hex("#3B2F84"), lipRatio: 0.1f);
        GlyphFont.DrawStyled(canvas, "PUZZLE TRAIL", title.Center.X, title.Center.Y - 0.5f * u, GlyphFont.Fit("PUZZLE TRAIL", 4.3f * u, 41 * u),
            Colors.White, Hex("#FFF2D6"), Hex("#2B2068"), 0.5f * u, null);

        var total = new RectF(left + 72 * u, rect.Y + 3.4f * u, 23.5f * u, 11.5f * u);
        CandyPanel(canvas, total, total.Height / 2f, Hex("#FFE96F"), Hex("#FFC21F"), Hex("#CC9200"), lipRatio: 0.1f);
        Star(canvas, total.X + 6.3f * u, total.Center.Y - 0.5f * u, 3.5f * u, Colors.White);
        string stars = progress.TrailStarTotal.ToString(System.Globalization.CultureInfo.InvariantCulture);
        GlyphFont.DrawStyled(canvas, stars, total.X + 14.8f * u, total.Center.Y - 0.5f * u, GlyphFont.Fit(stars, 4.1f * u, 10 * u),
            Colors.White, Colors.White, Hex("#8A5E00"), 0.5f * u, null);
    }
}
