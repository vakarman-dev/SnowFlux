using System.Diagnostics;
using System.Runtime.InteropServices;
using SkiaSharp;
using SnowFlux.Core;
using SnowFlux.Desktop;
using static SnowFlux.Desktop.Native;

// Run on an isolated Windows desktop with a freshly unpacked portable build.
internal static class Program
{
    [DllImport("user32.dll")] private static extern nint WindowFromPoint(Point point);
    [DllImport("user32.dll")] private static extern bool SetForegroundWindow(nint hwnd);
    [DllImport("user32.dll")] private static extern bool PostMessageW(nint hwnd, uint message, nint w, nint l);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern nint FindWindow(string? className, string title);

    private static void Check(bool success, string condition)
    {
        if (!success) throw new InvalidOperationException(condition);
        Console.WriteLine($"PASS  {condition}");
    }

    private static void WaitFor(Func<bool> ready, string condition)
    {
        var clock = Stopwatch.StartNew();
        while (clock.Elapsed.TotalSeconds < 20)
        {
            while (PeekMessageW(out var message, 0, 0, 0, 1)) DispatchMessageW(message);
            if (ready())
            {
                Check(true, condition);
                return;
            }
            Thread.Sleep(30);
        }
        throw new TimeoutException(condition);
    }

    private static void Main(string[] args)
    {
        if (!OperatingSystem.IsWindows() || args.Length != 1)
            throw new ArgumentException("Expected a path to the portable SnowFlux.exe on Windows.");
        string exe = Path.GetFullPath(args[0]);
        Check(File.Exists(exe) && File.Exists(Path.Combine(Path.GetDirectoryName(exe)!, "portable.flag")),
            "Portable executable and flag are present");
        Check(FindWindow(null, "SnowFlux.Overlay") == 0, "Test desktop is free of SnowFlux instances");
        var display = WindowTracker.Displays().First(d => d.Bounds.Contains(0, 0));
        var test = CreateWindowEx(0, "Button", "SnowFlux smoke target", Popup, 80, 110, 260, 140, 0, 0, 0, 0);
        Check(test != 0, "Created a test window");
        try
        {
            ShowWindow(test, 5);
            SetForegroundWindow(test);
            VerifyOverlay(test, display);
            VerifyPackage(test, display, exe);
        }
        finally
        {
            DestroyWindow(test);
        }
    }

    private static void VerifyOverlay(nint test, Display display)
    {
        var frame = WindowTracker.Scan().Single(w => w.Id == test);
        Check(frame.Collects && frame.Bounds.Top > 0, "Normal window is tracked");
        var world = new SnowWorld(display.Bounds, display.Scale, new(), 16, prefill: false);
        world.SetWindows([frame]);
        world.Banks.Single().Deposit(180, 15);
        var foreground = GetForegroundWindow();
        Check(WindowFromPoint(new(180, 180)) == test, "The target is hit-testable before overlay creation");
        using (var overlay = new LayeredWindow(frame.Bounds))
        {
            overlay.Canvas.Clear(SKColors.White);
            overlay.Present();
            uint required = ExTransparent | ExLayered | ExNoActivate | ExToolWindow | ExTopmost;
            Check((GetWindowLongW(overlay.Handle, ExStyle) & required) == required, "Overlay styles");
            Check(GetForegroundWindow() == foreground, "No focus change");
            Check(WindowFromPoint(new(180, 180)) == test, "Hit testing passes through an opaque overlay pixel");
            Check(!WindowTracker.Scan().Exists(w => w.Id == overlay.Handle), "The overlay cannot collect snow");
        }
        SetWindowPos(test, 0, 135, 120, 260, 140, 0);
        var moved = WindowTracker.Scan().Single(w => w.Id == test);
        world.SetWindows([moved]);
        Check(moved.Bounds != frame.Bounds && world.Flakes.Length > 0, "Moving a real HWND sheds accumulated snow");
        ShowWindow(test, 6);
        Check(!WindowTracker.Scan().Exists(w => w.Id == test), "Minimized window is excluded");
        ShowWindow(test, 9);
        SetForegroundWindow(test);
    }

    private static void VerifyPackage(nint test, Display display, string exe)
    {
        using var app = Process.Start(exe, "--tray")!;
        try
        {
            nint overlay = 0;
            WaitFor(() =>
            {
                if (app.HasExited) throw new InvalidOperationException($"App exited with {app.ExitCode}");
                overlay = FindWindow("Static", "SnowFlux.Overlay");
                return overlay != 0 && IsWindowVisible(overlay);
            }, "Packaged EXE started in tray mode and presented its overlay");
            Check(!IsWindowVisible(FindWindow(null, "SnowFlux")), "Settings hidden at login");
            var screen = display.Bounds;
            SetWindowPos(test, 0, screen.Left, screen.Top, screen.Width, screen.Height, 0);
            SetForegroundWindow(test);
            WaitFor(() => GetForegroundWindow() == test && !IsWindowVisible(overlay), "Fullscreen auto-pause hides overlay");
            SetWindowPos(test, 0, 135, 120, 260, 140, 0);
            WaitFor(() => IsWindowVisible(overlay), "Overlay resumes after fullscreen");

            using var second = Process.Start(exe)!;
            WaitFor(() => second.HasExited && second.ExitCode == 0 && IsWindowVisible(FindWindow(null, "SnowFlux")),
                "Second launch opens existing settings");
            var settings = FindWindow(null, "SnowFlux");
            PostMessageW(settings, 0x0010, 0, 0);
            WaitFor(() => !IsWindowVisible(settings) && !app.HasExited && IsWindowVisible(overlay),
                "Closing settings leaves the effect running");
        }
        finally
        {
            if (!app.HasExited) app.Kill();
            app.WaitForExit();
        }
    }
}
