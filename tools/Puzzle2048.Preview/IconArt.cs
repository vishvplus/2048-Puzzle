using Microsoft.Maui.Graphics;
using Microsoft.Maui.Graphics.Skia;
using Puzzle2048.Rendering;
using static Puzzle2048.Rendering.Painter;

/// <summary>
/// The app icon: the four candy tiles of the in-game logo, read as 20 over 48, drawn by the game's own renderer so the
/// icon and the game always match. The single-colour themed icon comes from tools/generate_monochrome_icon.py. Usage: --icons (repository folder)
/// </summary>
internal static class IconArt
{
    // The same colours as the logo, a little tilt each, as if they had just dropped into place
    private static readonly (string Digit, int Value, float Tilt)[] Tiles = [("2", 8, -5f), ("0", 32, 4f), ("4", 512, 4f), ("8", 2048, -5f)];

    public static void Run(string repository)
    {
        string icons = Path.Combine(repository, "src/Puzzle2048.App/Resources/AppIcon");
        // Android shows the middle two thirds of an adaptive icon; the tiles stay inside its safe circle
        Save(Path.Combine(icons, "appicon.png"), 1024, c => Background(c, 1024));
        Save(Path.Combine(icons, "appiconfg.png"), 1024, c => Group(c, 1024, 0.48f));
        Save(Path.Combine(repository, "store/play_store_icon_512.png"), 512, c =>
        {
            Background(c, 512);
            Group(c, 512, 0.8f);
        });
        Save(Path.Combine(repository, "src/Puzzle2048.App/Resources/Splash/splash.png"), 1024, c => Group(c, 1024, 0.62f));
    }

    private static void Background(ICanvas canvas, float side)
    {
        var area = new RectF(0, 0, side, side);
        canvas.SetFillPaint(new LinearGradientPaint(
            [new PaintGradientStop(0f, Color.FromArgb("#8F6BFF")), new PaintGradientStop(1f, Color.FromArgb("#3D2AA8"))],
            new Point(0.2, 0), new Point(0.8, 1)), area);
        canvas.FillRectangle(area);
        // A soft light behind the tiles
        canvas.SetFillPaint(new RadialGradientPaint(
            [new PaintGradientStop(0f, Color.FromArgb("#C9B5FF").WithAlpha(0.7f)), new PaintGradientStop(0.5f, Color.FromArgb("#C9B5FF").WithAlpha(0.22f)), new PaintGradientStop(1f, Color.FromArgb("#C9B5FF").WithAlpha(0f))],
            new Point(0.5, 0.42), 0.5), area);
        canvas.FillRectangle(area);
    }

    private static void Group(ICanvas canvas, float side, float share)
    {
        float group = side * share, gap = group * 0.045f, tile = (group - gap) / 2f, start = (side - group) / 2f;
        for (int i = 0; i < 4; i++)
        {
            (string digit, int value, float tilt) = Tiles[i];
            var rect = new RectF(start + i % 2 * (tile + gap), start + i / 2 * (tile + gap), tile, tile);
            canvas.SaveState();
            canvas.Rotate(tilt, rect.Center.X, rect.Center.Y);
            TileStyle style = Palette.ForValue(value);
            RectF face = CandyPanel(canvas, rect, tile * 0.26f, style.Light, style.Main, style.Edge, lipRatio: 0.1f);
            float size = face.Height * 0.62f;
            GlyphFont.DrawStyled(canvas, digit, face.Center.X, face.Center.Y, size,
                Colors.White, Color.FromArgb("#FFF2D6"), Darken(style.Edge, 0.4f), size * 0.11f, Colors.Black.WithAlpha(0.22f));
            canvas.RestoreState();
        }
    }

    private static void Save(string path, int side, Action<ICanvas> draw)
    {
        var context = new SkiaBitmapExportContext(side, side, 1f);
        draw(context.Canvas);
        context.WriteToFile(path);
        Console.WriteLine($"wrote {path}");
    }
}
