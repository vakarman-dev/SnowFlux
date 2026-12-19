using System.Text;
using SnowFlux.Core;
using static SnowFlux.Desktop.Native;

namespace SnowFlux.Desktop;

internal readonly record struct Display(RectI Bounds, float Scale);

internal static class WindowTracker
{
    public static List<Display> Displays()
    {
        var screens = new List<Display>();
        EnumDisplayMonitors(0, 0, (nint monitor, nint dc, ref Rect rect, nint data) =>
        {
            float scale = GetDpiForMonitor(monitor, 0, out uint dpi, out _) == 0 ? dpi / 96f : 1;
            if (rect.Right > rect.Left && rect.Bottom > rect.Top)
                screens.Add(new(rect.ToRect(), Math.Clamp(scale, 1, 5)));
            return true;
        }, 0);
        return screens;
    }

    // EnumWindows delivers top-level windows in Z order. Keep non-collecting
    // foreground rectangles too: they can hide the edge of a lower window.
    public static List<WindowFrame> Scan()
    {
        var windows = new List<WindowFrame>(48);
        nint shell = GetShellWindow();
        var buffer = new StringBuilder(128);
        EnumWindows((hwnd, _) =>
        {
            if (hwnd == shell || !IsWindowVisible(hwnd) || IsIconic(hwnd)) return true;
            uint style = GetWindowLongW(hwnd, ExStyle);
            if ((style & (ExTransparent | ExLayered)) == (ExTransparent | ExLayered)) return true;
            if (DwmGetWindowAttribute(hwnd, 14, out int cloaked, 4) == 0 && cloaked != 0) return true;
            if (DwmGetWindowAttribute(hwnd, 9, out Rect frame, 16) != 0 && !GetWindowRect(hwnd, out frame))
                return true;
            var bounds = frame.ToRect();
            if (bounds.Width < 2 || bounds.Height < 2) return true;
            GetClassName(hwnd, buffer, buffer.Capacity);
            string name = buffer.ToString();
            if (IsDesktop(name)) return true;
            bool collects = IsTaskbar(name)
                ? bounds.Width > bounds.Height && bounds.Height >= 10
                : !IsZoomed(hwnd) && (style & (ExToolWindow | ExNoActivate)) == 0 &&
                  bounds.Width >= 64 && bounds.Height >= 32 && name is not "#32768" and not "tooltips_class32";
            windows.Add(new(hwnd, bounds, collects));
            return true;
        }, 0);
        return windows;
    }

    public static RectI? ForegroundClient()
    {
        nint hwnd = GetForegroundWindow();
        if (hwnd == 0 || hwnd == GetShellWindow() || IsIconic(hwnd) || !IsWindowVisible(hwnd)) return null;
        var buffer = new StringBuilder(128);
        GetClassName(hwnd, buffer, buffer.Capacity);
        if (IsDesktop(buffer.ToString()) || IsTaskbar(buffer.ToString())) return null;
        Point origin = default;
        if (!GetClientRect(hwnd, out var rect) || !ClientToScreen(hwnd, ref origin)) return null;
        return new(origin.X, origin.Y, origin.X + rect.Right, origin.Y + rect.Bottom);
    }

    private static bool IsDesktop(string name) => name is "Progman" or "WorkerW" or "SHELLDLL_DefView";
    private static bool IsTaskbar(string name) => name is "Shell_TrayWnd" or "Shell_SecondaryTrayWnd";
}
