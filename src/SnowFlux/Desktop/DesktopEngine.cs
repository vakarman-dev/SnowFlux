using System.Diagnostics;
using System.Numerics;
using System.Runtime.InteropServices;
using SkiaSharp;
using SnowFlux.Core;
using SnowFlux.Rendering;

namespace SnowFlux.Desktop;

internal sealed record EffectState(SnowSettings Settings, bool Paused = false, bool Interactive = false);

internal sealed class DesktopEngine : IDisposable
{
    private sealed class Output(Display display, SnowSettings settings) : IDisposable
    {
        public Display Display { get; } = display;
        public LayeredWindow Window { get; } = new(display.Bounds);
        public SnowWorld World { get; } = new(display.Bounds, display.Scale, settings, Random.Shared.Next());
        public bool Suspended { get; set; }
        public void Dispose() => Window.Dispose();
    }

    private readonly Thread _thread;
    private readonly AutoResetEvent _wake = new(false);
    private volatile EffectState _effect;
    private volatile bool _stopping;
    private int _clear;
    public event Action? Escape;
    public event Action<bool>? FullscreenChanged;
    public event Action<Exception>? Failed;

    public DesktopEngine(EffectState initial)
    {
        _effect = initial;
        _thread = new Thread(Run) { Name = "SnowFlux desktop", IsBackground = true };
    }

    public void Start() => _thread.Start();

    public void Update(EffectState effect)
    {
        _effect = effect;
        _wake.Set();
    }

    public void Clear()
    {
        Interlocked.Exchange(ref _clear, 1);
        _wake.Set();
    }

    private void Run()
    {
        var outputs = new List<Output>();
        bool fastTimer = false;
        try
        {
            using var painter = new SnowPainter();
            var clock = Stopwatch.StartNew();
            double last = 0, nextScan = 0, nextDisplayCheck = 0, deadline = 0;
            bool fullscreen = false;
            EffectState? previous = null;
            while (!_stopping)
            {
                while (Native.PeekMessageW(out var message, 0, 0, 0, 1))
                {
                    if (message.Code is 0x007E or 0x02E0) nextDisplayCheck = 0; // display or DPI change
                    if (message.Code != 0x0010) Native.DispatchMessageW(message);
                }

                var effect = _effect;
                double now = clock.Elapsed.TotalSeconds;
                float dt = (float)(now - last);
                last = now;
                bool clear = Interlocked.Exchange(ref _clear, 0) != 0;
                if (now >= nextDisplayCheck)
                {
                    var displays = WindowTracker.Displays();
                    if (!displays.SequenceEqual(outputs.Select(o => o.Display)))
                    {
                        foreach (var output in outputs) output.Dispose();
                        outputs.Clear();
                        foreach (var display in displays) outputs.Add(new(display, effect.Settings));
                        nextScan = 0;
                    }
                    nextDisplayCheck = now + 1;
                }

                if (effect != previous)
                {
                    foreach (var output in outputs) output.World.Configure(effect.Settings);
                    previous = effect;
                    nextScan = 0;
                }
                if (effect.Interactive && Native.GetAsyncKeyState(0x1B) < 0) Escape?.Invoke();
                if (now >= nextScan)
                {
                    var client = effect.Settings.AutoPause ? WindowTracker.ForegroundClient() : null;
                    bool anyFullscreen = false;
                    foreach (var output in outputs)
                    {
                        output.Suspended = client is { } rect && DesktopLayout.IsFullscreen(output.Display.Bounds, rect);
                        anyFullscreen |= output.Suspended;
                    }
                    if (fullscreen != anyFullscreen)
                    {
                        fullscreen = anyFullscreen;
                        FullscreenChanged?.Invoke(fullscreen);
                    }

                    if (!effect.Paused && outputs.Exists(o => !o.Suspended))
                    {
                        var windows = WindowTracker.Scan();
                        foreach (var output in outputs)
                            if (!output.Suspended) output.World.SetWindows(CollectionsMarshal.AsSpan(windows));
                    }
                    nextScan = now + 0.08;
                }

                bool active = false;
                bool cursorAvailable = (effect.Settings.Cursor || effect.Interactive) && !effect.Paused;
                Native.Point cursor = default;
                cursorAvailable = cursorAvailable && Native.GetCursorPos(out cursor);
                foreach (var output in outputs)
                {
                    if (clear) output.World.Clear();
                    if (effect.Paused || output.Suspended)
                    {
                        output.Window.Hide();
                        output.World.ResetGesture();
                        continue;
                    }
                    active = true;
                    var bounds = output.Display.Bounds;
                    Vector2? local = cursorAvailable && bounds.Contains(cursor.X, cursor.Y)
                        ? new(cursor.X - bounds.Left, cursor.Y - bounds.Top) : null;
                    output.World.Advance(dt, local, effect.Interactive);
                    var canvas = output.Window.Canvas;
                    canvas.Clear(SKColors.Transparent);
                    painter.Draw(canvas, output.World);
                    output.Window.Present();
                }

                if (active && !fastTimer) fastTimer = Native.timeBeginPeriod(1) == 0;
                if (!active && fastTimer)
                {
                    Native.timeEndPeriod(1);
                    fastTimer = false;
                }
                // Pace against absolute deadlines to avoid accumulating rounding error.
                double interval = active ? 1d / effect.Settings.Fps : 0.2;
                deadline = Math.Max(now, deadline) + interval;
                int wait = Math.Max(0, (int)Math.Round((deadline - clock.Elapsed.TotalSeconds) * 1000));
                if (_wake.WaitOne(wait)) deadline = 0;
            }
        }
        catch (Exception ex)
        {
            Failed?.Invoke(ex);
        }
        finally
        {
            if (fastTimer) Native.timeEndPeriod(1);
            foreach (var output in outputs) output.Dispose();
        }
    }

    public void Dispose()
    {
        _stopping = true;
        _wake.Set();
        _thread.Join();
        _wake.Dispose();
    }
}
