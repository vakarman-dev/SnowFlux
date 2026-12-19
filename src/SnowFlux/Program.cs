using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Threading;

namespace SnowFlux;

internal static class Program
{
    private const string Instance = @"Local\SnowFlux.Desktop";
    private const string OpenEvent = Instance + ".Open";

    [STAThread]
    public static int Main(string[] args)
    {
        if (!OperatingSystem.IsWindows())
        {
            if (args.Contains("--preview")) return Start(args);
            Console.Error.WriteLine("SnowFlux requires Windows 10/11 x64. Use --preview to test the settings panel only.");
            return 1;
        }

        using var mutex = new Mutex(true, Instance, out bool first);
        using var open = new EventWaitHandle(false, EventResetMode.AutoReset, OpenEvent);
        if (!first)
        {
            if (!args.Contains("--tray")) open.Set();
            return 0;
        }

        try
        {
            var listener = ThreadPool.RegisterWaitForSingleObject(open, (_, _) =>
                Dispatcher.UIThread.Post(() => (Application.Current as App)?.ShowSettings()), null, -1, false);
            try { return Start(args); }
            finally { listener.Unregister(null); }
        }
        catch (Exception ex)
        {
            ShowError(ex);
            return 1;
        }
        finally
        {
            mutex.ReleaseMutex();
        }
    }

    private static int Start(string[] args) =>
        AppBuilder.Configure<App>().UsePlatformDetect().WithInterFont().StartWithClassicDesktopLifetime(args, ShutdownMode.OnExplicitShutdown);

    public static void ShowError(Exception ex)
    {
        if (OperatingSystem.IsWindows()) MessageBoxW(0, ex.ToString(), "SnowFlux", 0x10);
        else Console.Error.WriteLine(ex);
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int MessageBoxW(nint hwnd, string message, string title, uint flags);
}
