using System.ComponentModel;
using SkiaSharp;
using SnowFlux.Core;
using static SnowFlux.Desktop.Native;

namespace SnowFlux.Desktop;

/// <summary>A non-activating HWND and a reusable top-down BGRA bitmap. All calls
/// including destruction must run on the thread that owns the HWND.</summary>
internal sealed class LayeredWindow : IDisposable
{
    private readonly nint _dc, _bitmap, _old;
    private readonly Point _position, _size;
    private readonly SKSurface _surface;
    private bool _visible;
    private bool _disposed;
    public nint Handle { get; }
    public SKCanvas Canvas => _surface.Canvas;

    public LayeredWindow(RectI screen)
    {
        _position = new(screen.Left, screen.Top);
        _size = new(screen.Width, screen.Height);
        try
        {
            Handle = CreateWindowEx(ExLayered | ExTransparent | ExNoActivate | ExToolWindow | ExTopmost,
                "Static", "SnowFlux.Overlay", Popup, screen.Left, screen.Top, screen.Width, screen.Height,
                0, 0, 0, 0);
            if (Handle == 0) throw new Win32Exception();
            _dc = CreateCompatibleDC(0);
            if (_dc == 0) throw new Win32Exception();
            var info = new BitmapInfo
            {
                Size = 40, Width = screen.Width, Height = -screen.Height, Planes = 1, BitCount = 32
            };
            _bitmap = CreateDIBSection(_dc, info, 0, out nint address, 0, 0);
            if (_bitmap == 0 || address == 0) throw new Win32Exception();
            _old = SelectObject(_dc, _bitmap);
            if (_old == 0) throw new Win32Exception();
            var format = new SKImageInfo(screen.Width, screen.Height, SKColorType.Bgra8888, SKAlphaType.Premul);
            _surface = SKSurface.Create(format, address, format.RowBytes)
                ?? throw new InvalidOperationException("Could not create the Skia overlay surface.");
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    public void Present()
    {
        var blend = new Blend { Alpha = 255, AlphaFormat = 1 };
        Point zero = default;
        if (!UpdateLayeredWindow(Handle, 0, _position, _size, _dc, zero, 0, blend, 2))
            throw new Win32Exception();
        if (!_visible)
        {
            // HWND_TOPMOST, SWP_NOMOVE | NOSIZE | NOACTIVATE | SHOWWINDOW.
            SetWindowPos(Handle, -1, 0, 0, 0, 0, 0x53);
            _visible = true;
        }
    }

    public void Hide()
    {
        if (_visible) ShowWindow(Handle, 0);
        _visible = false;
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _surface?.Dispose();
        if (_old != 0) SelectObject(_dc, _old);
        if (_bitmap != 0) DeleteObject(_bitmap);
        if (_dc != 0) DeleteDC(_dc);
        if (Handle != 0) DestroyWindow(Handle);
    }
}
