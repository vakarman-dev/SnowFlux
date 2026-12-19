using System.Diagnostics;
using System.Numerics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Threading;
using SkiaSharp;
using SnowFlux.Core;
using SnowFlux.Desktop;

namespace SnowFlux.Rendering;

// The preview runs the same simulation in a small viewport on the UI thread.
// Bake the static landscape once. The desktop renderer never draws this scene.
internal sealed class Preview : IDisposable
{
    private const int Width = 422, Height = 203, Resolution = 2;
    private readonly SnowWorld _world = new(new(0, 0, Width, Height), 0.52f, new(), 87);
    private readonly SnowPainter _painter = new();
    private readonly SKImage _background = Landscape.Create(Width, Height, Resolution);
    private readonly WriteableBitmap _image = new(new PixelSize(Width * Resolution, Height * Resolution),
        new Avalonia.Vector(96, 96), PixelFormat.Bgra8888, AlphaFormat.Premul);
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromMilliseconds(33) };
    private readonly Stopwatch _clock = new();
    private readonly Image _control;
    private Vector2? _pointer;
    private bool _visible;
    private EffectState _effect = new(new());

    public Preview(Image control)
    {
        _control = control;
        _control.Source = _image;
        _world.SetWindows([new(1, new(88, 66, 278, 158)), new(2, new(0, 184, Width, Height), IsTaskbar: true)]);
        // Start with a visible example of accumulation, then let it evolve.
        for (int i = 0; i < 80; i++) _world.Advance(0.1f);
        _control.PointerMoved += (_, e) =>
        {
            var point = e.GetPosition(_control);
            _pointer = new((float)(point.X * Width / _control.Bounds.Width), (float)(point.Y * Height / _control.Bounds.Height));
        };
        _control.PointerExited += (_, _) => _pointer = null;
        _timer.Tick += (_, _) =>
        {
            float elapsed = (float)_clock.Elapsed.TotalSeconds;
            _clock.Restart();
            _world.Advance(elapsed, _pointer, _effect.Interactive);
            Render();
        };
    }

    public bool Visible
    {
        set
        {
            _visible = value;
            _clock.Restart();
            _timer.IsEnabled = value && !_effect.Paused;
            if (value) Render();
        }
    }

    public void Update(EffectState effect)
    {
        _effect = effect;
        _world.Configure(effect.Settings);
        if (!effect.Interactive) _world.ResetGesture();
        if (_visible) Visible = true;
    }

    public void Clear()
    {
        _world.Clear();
        Render();
    }

    private void Render()
    {
        using (var buffer = _image.Lock())
        {
            var info = new SKImageInfo(buffer.Size.Width, buffer.Size.Height, SKColorType.Bgra8888, SKAlphaType.Premul);
            using var surface = SKSurface.Create(info, buffer.Address, buffer.RowBytes);
            surface.Canvas.DrawImage(_background, 0, 0);
            surface.Canvas.Scale(Resolution);
            _painter.Draw(surface.Canvas, _world);
        }
        _control.InvalidateVisual();
    }

    public void Dispose()
    {
        _timer.Stop();
        _painter.Dispose();
        _background.Dispose();
        _image.Dispose();
    }
}
