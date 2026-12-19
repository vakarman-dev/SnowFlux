namespace SnowFlux.Core;

// Half-open rectangles in physical desktop pixels, including negative origins.
public readonly record struct RectI(int Left, int Top, int Right, int Bottom)
{
    public int Width => Right - Left;
    public int Height => Bottom - Top;
    public bool Contains(int x, int y) => x >= Left && x < Right && y >= Top && y < Bottom;
    public bool Covers(RectI other, int tolerance = 0) =>
        Left <= other.Left + tolerance && Top <= other.Top + tolerance &&
        Right >= other.Right - tolerance && Bottom >= other.Bottom - tolerance;
}

public readonly record struct WindowFrame(
    long Id, RectI Bounds, bool Collects = true, bool IsTaskbar = false, RectI? Client = null);

// A continuous, unobstructed stretch of one window, in monitor-local pixels.
public readonly record struct Ledge(long Id, int Left, int Right, int Y, int Headroom, bool IsTaskbar = false);

public static class DesktopLayout
{
    // Use the client area: a maximized app may have a monitor-sized frame, but
    // its title bar is still visible. Borderless video and games fill the client.
    public static bool IsFullscreen(RectI screen, RectI client) => client.Covers(screen, 1);

    public static bool ShouldPause(RectI screen, ReadOnlySpan<WindowFrame> windows, long foreground)
    {
        // A video can remain fullscreen while the user works on another display.
        // Ignore fullscreen windows hidden behind a normal app at the screen center.
        int x = screen.Left + screen.Width / 2, y = screen.Top + screen.Height / 2;
        bool covered = false;
        foreach (var window in windows)
        {
            if (window.Client is not { } client || window.IsTaskbar) continue;
            if ((!covered || window.Id == foreground) && IsFullscreen(screen, client)) return true;
            if (window.Bounds.Contains(x, y)) covered = true;
        }
        return false;
    }

    public static List<Ledge> Resolve(RectI screen, IReadOnlyList<WindowFrame> frontToBack, int depth)
    {
        var result = new List<Ledge>();
        var spans = new List<Ledge>();
        for (int i = 0; i < frontToBack.Count; i++)
        {
            var window = frontToBack[i];
            var bounds = window.Bounds;
            int y = bounds.Top;
            int left = Math.Max(screen.Left, bounds.Left);
            int right = Math.Min(screen.Right, bounds.Right);
            if (!window.Collects || y <= screen.Top || y >= screen.Bottom || left >= right || depth <= 0)
                continue;

            // An auto-hidden taskbar can leave a one-pixel activation strip.
            if (window.IsTaskbar && Math.Min(bounds.Bottom, screen.Bottom) - y < 8) continue;

            spans.Clear();
            spans.Add(new(window.Id, left, right, y, Math.Min(depth, y - screen.Top), window.IsTaskbar));
            for (int j = 0; j < i && spans.Count != 0; j++)
            {
                var cover = frontToBack[j].Bounds;
                if (cover.Top > y || cover.Bottom <= y - depth || cover.Right <= left || cover.Left >= right)
                    continue;

                // A window above the ledge can leave room for a shorter bank.
                int headroom = y - cover.Bottom;
                for (int k = spans.Count - 1; k >= 0; k--)
                {
                    var span = spans[k];
                    int a = Math.Max(span.Left, cover.Left);
                    int b = Math.Min(span.Right, cover.Right);
                    if (a >= b || headroom >= span.Headroom)
                        continue;

                    spans.RemoveAt(k);
                    if (span.Left < a) spans.Add(span with { Right = a });
                    if (b < span.Right) spans.Add(span with { Left = b });
                    if (headroom > 0) spans.Add(span with { Left = a, Right = b, Headroom = headroom });
                }
            }

            foreach (var span in spans)
                result.Add(span with { Left = span.Left - screen.Left, Right = span.Right - screen.Left, Y = y - screen.Top });
        }
        result.Sort((a, b) => a.Y != b.Y ? a.Y.CompareTo(b.Y) : a.Left.CompareTo(b.Left));
        return result;
    }
}
