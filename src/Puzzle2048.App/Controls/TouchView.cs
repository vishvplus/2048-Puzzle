using Puzzle2048.Rendering;

namespace Puzzle2048.App.Controls;

public enum TouchPhase
{
    Down,
    Move,
    Up,
    Cancel,
}

/// <summary>
/// A drawing surface that reports raw touches straight from the Android view: no gesture recogniser in between, and
/// every event of the touch, so a swipe is decided the moment it is clear and buttons sink the moment they are touched.
/// Points are in the same units the drawing uses; times are in milliseconds.
/// </summary>
public sealed class TouchView : GraphicsView
{
    public event Action<TouchPhase, PointF, long>? Touched;

    /// <summary>The native view exists now, for example to ask it for a high refresh rate.</summary>
    public event Action? Ready;

    protected override void OnHandlerChanged()
    {
        base.OnHandlerChanged();
#if ANDROID
        if (Handler?.PlatformView is Android.Views.View view)
        {
            view.Touch -= OnNativeTouch;
            view.Touch += OnNativeTouch;
            Ready?.Invoke();
        }
#endif
    }

#if ANDROID
    private void OnNativeTouch(object? sender, Android.Views.View.TouchEventArgs e)
    {
        if (e.Event is not { } motion)
            return;
        e.Handled = true;

        // The same pixel-to-dp mapping the drawing uses: MAUI rounds the view to whole dp on each axis
        var view = (Android.Views.View)sender!;
        float density = Sprites.PixelScale;
        float logicalWidth = MathF.Max(1f, MathF.Round(view.Width / density));
        float logicalHeight = MathF.Max(1f, MathF.Round(view.Height / density));
        var point = new PointF(motion.GetX() * logicalWidth / MathF.Max(1, view.Width), motion.GetY() * logicalHeight / MathF.Max(1, view.Height));
        TouchPhase? phase = motion.ActionMasked switch
        {
            Android.Views.MotionEventActions.Down => TouchPhase.Down,
            Android.Views.MotionEventActions.Move => TouchPhase.Move,
            Android.Views.MotionEventActions.Up => TouchPhase.Up,
            Android.Views.MotionEventActions.Cancel => TouchPhase.Cancel,
            _ => null,
        };
        if (phase is { } known)
            Touched?.Invoke(known, point, motion.EventTime);
    }
#endif
}
