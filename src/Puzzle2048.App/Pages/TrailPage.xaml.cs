using Puzzle2048.App.Controls;
using Puzzle2048.App.Services;
using Puzzle2048.Core;
using Puzzle2048.Rendering;

namespace Puzzle2048.App.Pages;

/// <summary>The map of the hundred Puzzle Trail levels.</summary>
public partial class TrailPage : ContentPage
{
    private const float TapSlop = 10;
    private const long IdleRedrawMilliseconds = 33;

    private readonly IFrameTicker _frames = AppServices.Frames;
    private readonly TrailScene _scene;
    private bool _looping;
    private bool _opening;
    private long _frameTime;
    private long _lastDraw;
    private Window? _window;

    private bool _dragging;
    private PointF _touchStart;
    private float _lastY;
    private long _lastTime;
    private float _velocity;

    public TrailPage()
    {
        InitializeComponent();
        _frameTime = _frames.Now;
        _scene = new TrailScene { Progress = AppServices.Progress, Clock = () => _frameTime };
        MapView.Drawable = _scene;
        MapView.Touched += OnTouched;
        MapView.Ready += OnMapReady;
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        _opening = false;
        UpdateAdVisibility();
        AppServices.Billing.AdsRemovedChanged += UpdateAdVisibility;
        _window = Window;
        if (_window is not null)
        {
            _window.Stopped += OnAppStopped;
            _window.Resumed += OnAppResumed;
        }
        _scene.CenterOn(AppServices.Progress.TrailCurrent);
        StartLoop();
    }

    protected override void OnDisappearing()
    {
        base.OnDisappearing();
        AppServices.Billing.AdsRemovedChanged -= UpdateAdVisibility;
        if (_window is not null)
        {
            _window.Stopped -= OnAppStopped;
            _window.Resumed -= OnAppResumed;
            _window = null;
        }
        StopLoop();
    }

    private void OnAppStopped(object? sender, EventArgs e) => StopLoop();

    private void OnAppResumed(object? sender, EventArgs e) => StartLoop();

    private void UpdateAdVisibility() => Ad.IsVisible = !AppServices.Progress.AdsRemoved;

    private void StartLoop()
    {
        if (_looping)
            return;
        _looping = true;
        _frameTime = _frames.Now;
        _frames.Frame += OnFrame;
        _frames.Start();
        OnMapReady();
    }

    private void StopLoop()
    {
        if (!_looping)
            return;
        _looping = false;
        _frames.Frame -= OnFrame;
        _frames.Stop();
        _frames.RequestHighRefreshRate(MapView.Handler?.PlatformView, false);
    }

    private void OnMapReady()
    {
        if (_looping)
            _frames.RequestHighRefreshRate(MapView.Handler?.PlatformView, true);
    }

    private void OnFrame(long frameTime)
    {
        _frameTime = frameTime;
        if (_scene.IsMoving || frameTime - _lastDraw >= IdleRedrawMilliseconds)
        {
            _lastDraw = frameTime;
            MapView.Invalidate();
        }
    }

    // ------------------------------------------------------------------ input

    private void OnTouched(TouchPhase phase, PointF point, long time)
    {
        switch (phase)
        {
            case TouchPhase.Down:
                _dragging = false;
                _touchStart = point;
                _lastY = point.Y;
                _lastTime = time;
                _velocity = 0;
                // A finger on a moving map stops it, and that touch is not a tap on whatever happens to be there
                bool wasMoving = _scene.IsMoving;
                _scene.BeginDrag();
                _scene.BackHeld = _scene.IsBack(point);
                _scene.HeldLevel = wasMoving || _scene.BackHeld ? 0 : _scene.LevelAt(point);
                break;

            case TouchPhase.Move:
                if (!_dragging && point.Distance(_touchStart) < TapSlop)
                    break;
                if (!_dragging)
                {
                    _dragging = true;
                    _scene.HeldLevel = 0;
                    _scene.BackHeld = false;
                    _lastY = point.Y;
                    _lastTime = time;
                    break;
                }
                float dy = point.Y - _lastY;
                _scene.Drag(dy);
                if (time > _lastTime)
                    _velocity = _velocity * 0.4f + dy / (time - _lastTime) * 0.6f;
                _lastY = point.Y;
                _lastTime = time;
                break;

            case TouchPhase.Up:
                int level = _scene.HeldLevel;
                bool back = _scene.BackHeld;
                _scene.HeldLevel = 0;
                _scene.BackHeld = false;
                // A finger that rested before lifting does not throw the map
                _scene.EndDrag(_dragging && time - _lastTime < 60 ? _velocity : 0);
                if (back)
                    _ = Navigation.PopAsync();
                else if (level > 0)
                    _ = OpenAsync(level);
                break;

            default:
                _scene.HeldLevel = 0;
                _scene.BackHeld = false;
                _scene.EndDrag(0);
                break;
        }
        MapView.Invalidate();
    }

    private async Task OpenAsync(int level)
    {
        if (_opening)
            return;
        AppServices.Sound.Play(Sfx.Tap);
        if (!AppServices.Progress.IsTrailOpen(level))
        {
            _scene.Refuse(level);
            return;
        }
        _opening = true;
        await Navigation.PushAsync(new GamePage(TrailLevels.Get(level)));
    }
}
