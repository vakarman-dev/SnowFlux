using System.Security;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Platform;
using Avalonia.Styling;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;
using SnowFlux.Core;
using SnowFlux.Desktop;
using SnowFlux.UI;

namespace SnowFlux;

public sealed class App : Application
{
    private readonly DispatcherTimer _save = new() { Interval = TimeSpan.FromMilliseconds(300) };
    private readonly NativeMenuItem _open = new(), _pause = new(), _play = new(), _clear = new(), _exit = new();
    private IClassicDesktopStyleApplicationLifetime _lifetime = null!;
    private MainWindow _window = null!;
    private TrayIcon? _tray;
    private DesktopEngine? _engine;
    private SettingsStore? _store;
    private EffectState _effect = new(new());
    private bool _exiting;
    private bool _autoPaused;
    private bool _startup;

    public override void Initialize()
    {
        Name = "SnowFlux";
        RequestedThemeVariant = ThemeVariant.Dark;
        Styles.Add(new FluentTheme());
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is not IClassicDesktopStyleApplicationLifetime desktop)
        {
            base.OnFrameworkInitializationCompleted();
            return;
        }
        _lifetime = desktop;
        bool preview = !OperatingSystem.IsWindows() || _lifetime.Args!.Contains("--preview");
        if (!preview)
        {
            string folder = File.Exists(Path.Combine(AppContext.BaseDirectory, "portable.flag"))
                ? Path.Combine(AppContext.BaseDirectory, "data")
                : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SnowFlux");
            _store = new(Path.Combine(folder, "settings.json"));
            _effect = new(_store.Load());
            _save.Tick += (_, _) => Save();
        }

        _window = new MainWindow();
        _window.Initialize(_effect.Settings, preview);
        _window.Changed += settings => Apply(_effect with { Settings = settings });
        _window.TogglePause += TogglePause;
        _window.TogglePlay += TogglePlay;
        _window.ClearSnow += Clear;
        _window.ToggleStartup += () => SetStartup(!_startup);
        _window.Quit += Quit;
        _window.Closing += (_, e) =>
        {
            if (_exiting) return;
            e.Cancel = true;
            if (preview) Dispatcher.UIThread.Post(Quit);
            else _window.Hide();
        };
        _lifetime.Exit += (_, _) =>
        {
            if (_save.IsEnabled) Save();
            _engine?.Dispose();
            _tray?.Dispose();
            _window.DisposePreview();
        };
        if (!preview)
        {
            SetStartup(null);
            CreateTray();
            _engine = new DesktopEngine(_effect);
            _engine.Escape += () => Dispatcher.UIThread.Post(() =>
            {
                if (_effect.Interactive) TogglePlay();
            });
            _engine.FullscreenChanged += paused => Dispatcher.UIThread.Post(() =>
            {
                _autoPaused = paused;
                Refresh();
            });
            _engine.Failed += ex => Dispatcher.UIThread.Post(() =>
            {
                Program.ShowError(ex);
                Quit();
            });
            _engine.Start();
        }
        Refresh();
        if (preview || !_lifetime.Args!.Contains("--tray")) ShowSettings();
        base.OnFrameworkInitializationCompleted();
    }

    private void SetStartup(bool? value)
    {
        try
        {
            if (value.HasValue) Startup.Enabled = value.Value;
            _startup = Startup.Enabled;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or SecurityException)
        {
            _window.ReportError("Не удалось изменить автозапуск", "Cannot access startup settings");
        }
        Refresh();
    }

    private void CreateTray()
    {
        _open.Click += (_, _) => ShowSettings();
        _pause.Click += (_, _) => TogglePause();
        _play.Click += (_, _) => TogglePlay();
        _clear.Click += (_, _) => Clear();
        _exit.Click += (_, _) => Quit();
        using var icon = AssetLoader.Open(new Uri("avares://SnowFlux/Assets/tray.ico"));
        _tray = new TrayIcon
        {
            Icon = new WindowIcon(icon),
            Menu = new NativeMenu { _open, new NativeMenuItemSeparator(), _pause, _play, _clear,
                new NativeMenuItemSeparator(), _exit },
            IsVisible = true
        };
        _tray.Clicked += (_, _) => ShowSettings();
        TrayIcon.SetIcons(this, new TrayIcons { _tray });
    }

    private void TogglePause() => Apply(_effect with { Paused = !_effect.Paused, Interactive = false });
    private void TogglePlay() => Apply(_effect with { Interactive = !_effect.Interactive, Paused = false });

    private void Clear()
    {
        _engine?.Clear();
        _window.ClearPreview();
    }

    private void Apply(EffectState value)
    {
        if (_effect.Settings != value.Settings && _store != null)
        {
            _save.Stop();
            _save.Start();
        }
        _effect = value;
        _engine?.Update(value);
        Refresh();
    }

    private void Save()
    {
        _save.Stop();
        try { _store?.Save(_effect.Settings); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _window.ReportError("Не удалось сохранить настройки", "Could not save settings");
        }
    }

    private void Refresh()
    {
        bool ru = _effect.Settings.Language == "ru";
        _window.Update(_effect, _startup, _autoPaused);
        if (_tray == null) return;
        _open.Header = ru ? "Настройки" : "Settings";
        _pause.Header = _effect.Paused ? (ru ? "Продолжить" : "Resume") : (ru ? "Пауза" : "Pause");
        _play.Header = _effect.Interactive ? (ru ? "Завершить игру (Esc)" : "Stop playing (Esc)")
            : (ru ? "Интерактивный режим" : "Interactive mode");
        _clear.Header = ru ? "Очистить снег" : "Clear snow";
        _exit.Header = ru ? "Выход" : "Exit";
        _tray.ToolTipText = _effect.Paused ? (ru ? "SnowFlux · Пауза" : "SnowFlux · Paused")
            : _autoPaused ? (ru ? "SnowFlux · Автопауза" : "SnowFlux · Auto-paused") : "SnowFlux";
    }

    internal void ShowSettings()
    {
        if (_exiting) return;
        _window.Show();
        _window.WindowState = WindowState.Normal;
        _window.Activate();
    }

    private void Quit()
    {
        if (_exiting) return;
        _exiting = true;
        _lifetime.Shutdown();
    }
}
