using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Media;
using SnowFlux.Core;
using SnowFlux.Desktop;
using SnowFlux.Rendering;
using Shape = Avalonia.Controls.Shapes.Path;

namespace SnowFlux.UI;

public sealed partial class MainWindow : Window
{
    private static readonly (string Ru, string En, string Icon)[] Parameters =
    [
        ("Интенсивность", "Intensity", "M4,4 V6 M10,2 V4 M16,4 V6 M4,12 V14 M10,10 V12 M16,12 V14 M10,17 V18"),
        ("Скорость падения", "Fall speed", "M5,3 V14 M2,11 L5,14 L8,11 M14,6 V17 M11,14 L14,17 L17,14"),
        ("Размер снежинок", "Flake size", "M10,1 V19 M2,5 L18,15 M18,5 L2,15 M7,3 L10,6 L13,3 M7,17 L10,14 L13,17"),
        ("Ветер", "Wind", "M2,6 H10 A2.4,2.4 0 1 0 8,3 M1,10 H16 A2.5,2.5 0 1 0 14,6 M3,14 H12 A2.5,2.5 0 1 1 10,17"),
        ("Глубина сугробов", "Drift depth", "M1,14 L7,5 L11,10 L14,7 L19,14 Z M2,18 H18"),
        ("Таяние", "Melting", "M10,1 C8,5 4,9 4,12 A6,6 0 0 0 16,12 C16,9 12,5 10,1 Z M7,12 Q7,15 10,15")
    ];

    private readonly List<(Slider Slider, TextBlock Name, TextBlock Value)> _rows = [];
    private readonly Preview _preview;
    private SnowSettings _settings = new();
    private bool _previewOnly;
    private bool _error;

    internal event Action<SnowSettings>? Changed;
    internal event Action? TogglePause, TogglePlay, ToggleStartup, ClearSnow, Quit;

    public MainWindow()
    {
        InitializeComponent();
        _preview = new Preview(Scene);
        Opened += (_, _) => FitScreen();
        ScalingChanged += (_, _) => FitScreen();
        PropertyChanged += (_, e) =>
        {
            if (e.Property == IsVisibleProperty || e.Property == WindowStateProperty)
                _preview.Visible = IsVisible && WindowState != WindowState.Minimized;
        };
    }

    private void FitScreen()
    {
        var screen = Screens.ScreenFromWindow(this);
        if (screen is null) return;
        double factor = Math.Min(1, Math.Min((screen.WorkingArea.Width - 16) / (936 * RenderScaling),
            (screen.WorkingArea.Height - 16) / (706 * RenderScaling)));
        Width = 936 * factor;
        Height = 706 * factor;
        var area = screen.WorkingArea;
        int right = area.Right - (int)Math.Ceiling(Width * RenderScaling);
        int bottom = area.Bottom - (int)Math.Ceiling(Height * RenderScaling);
        Position = new PixelPoint(Math.Clamp(Position.X, area.X, Math.Max(right, area.X)),
            Math.Clamp(Position.Y, area.Y, Math.Max(bottom, area.Y)));
    }

    internal void Initialize(SnowSettings settings, bool previewOnly)
    {
        _settings = settings;
        _previewOnly = previewOnly;
        int[] values = [settings.Intensity, settings.Speed, settings.Size, settings.Wind, settings.Depth, settings.Melt];
        for (int i = 0; i < Parameters.Length; i++)
        {
            var label = new TextBlock { Classes = { "field" } };
            var value = new TextBlock { Classes = { "percent" } };
            var slider = new Slider { Margin = new Thickness(0, -6, 0, 0), Minimum = i == 3 ? -100 : 0, Maximum = 100, Value = values[i] };
            var icon = new Shape { Classes = { "symbol" }, Data = Geometry.Parse(Parameters[i].Icon) };
            var heading = new Grid { ColumnDefinitions = new("28,*,Auto"), Height = 22 };
            Grid.SetColumn(label, 1);
            Grid.SetColumn(value, 2);
            heading.Children.AddRange([icon, label, value]);
            Fields.Children.Add(new StackPanel { Children = { heading, slider } });
            _rows.Add((slider, label, value));
            slider.ValueChanged += (_, _) => UpdateSettings();
        }

        Fps.ItemsSource = new[] { 30, 60, 90, 120 };
        Fps.SelectedItem = settings.Fps;
        Fps.SelectionChanged += (_, _) => UpdateSettings();
        CursorSwitch.Click += (_, _) => UpdateSettings();
        AutoSwitch.Click += (_, _) => UpdateSettings();
        StartupSwitch.IsEnabled = !previewOnly;
        StartupSwitch.Click += (_, _) => ToggleStartup?.Invoke();
        PlaySwitch.Click += (_, _) => TogglePlay?.Invoke();
        Russian.Click += (_, _) => Changed?.Invoke(_settings with { Language = "ru" });
        English.Click += (_, _) => Changed?.Invoke(_settings with { Language = "en" });
        Minimize.Click += (_, _) => WindowState = WindowState.Minimized;
        Dismiss.Click += (_, _) => Close();
        PauseButton.Click += (_, _) => TogglePause?.Invoke();
        ClearButton.Click += (_, _) => ClearSnow?.Invoke();
        ExitButton.Click += (_, _) => Quit?.Invoke();
        KeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape && PlaySwitch.IsChecked == true) TogglePlay?.Invoke();
        };
    }

    private void DragWindow(object? sender, PointerPressedEventArgs args)
    {
        if (args.GetCurrentPoint(this).Properties.IsLeftButtonPressed) BeginMoveDrag(args);
    }

    private void UpdateSettings()
    {
        int Read(int index) => (int)Math.Round(_rows[index].Slider.Value);
        Changed?.Invoke(_settings with
        {
            Intensity = Read(0), Speed = Read(1), Size = Read(2), Wind = Read(3), Depth = Read(4), Melt = Read(5),
            Cursor = CursorSwitch.IsChecked == true, AutoPause = AutoSwitch.IsChecked == true,
            Fps = Fps.SelectedItem is int fps ? fps : _settings.Fps
        });
    }

    internal void Update(EffectState effect, bool startup, bool autoPaused)
    {
        _settings = effect.Settings;
        bool ru = _settings.Language == "ru";
        string T(string russian, string english) => ru ? russian : english;
        Russian.Classes.Set("selected", ru);
        English.Classes.Set("selected", !ru);
        Heading.Text = T("Снегопад", "Snowfall");
        Subheading.Text = T("Настройте снег и проверьте эффект на предпросмотре.", "Adjust the snow and try it in the live preview.");
        PreviewLabel.Text = T("ПРЕДПРОСМОТР", "LIVE PREVIEW");
        LiveDot.Opacity = effect.Paused ? 0.3 : 1;
        ClearLabel.Text = T("Очистить снег", "Clear snow");
        PauseLabel.Text = effect.Paused ? T("Возобновить", "Resume snow") : T("Снег включён", "Snow is on");
        PauseIcon.Data = Geometry.Parse(effect.Paused ? "M1,0 L12,7 L1,14 Z" : "M0,0 H4 V13 H0 Z M8,0 H12 V13 H8 Z");
        ToolTip.SetTip(PauseButton, effect.Paused ? T("Продолжить", "Resume") : T("Приостановить", "Pause"));
        ToolTip.SetTip(Dismiss, _previewOnly ? T("Закрыть", "Close") : T("Свернуть в трей", "Hide in tray"));
        ToolTip.SetTip(Minimize, T("Свернуть", "Minimize"));
        ExitLabel.Text = T("Выход", "Exit");
        PlayHint.Text = effect.Interactive
            ? T("Замрите на полсекунды и резко сдвиньте курсор для броска. Esc — выход.",
                "Hold still for half a second, then flick to throw. Press Esc to stop.")
            : T("Смахивайте снег и бросайте снежки курсором. Клики проходят сквозь снег.",
                "Sweep drifts and throw snowballs with the pointer. Clicks pass through the snow.");
        SetSwitch(PlaySwitch, PlayLabel, T("Интерактивный режим", "Interactive mode"), effect.Interactive);
        SetSwitch(CursorSwitch, CursorLabel, T("Реакция на\nкурсор", "Cursor\ninteraction"), _settings.Cursor);
        SetSwitch(AutoSwitch, AutoLabel, T("Автопауза на\nполном экране", "Fullscreen\nauto-pause"), _settings.AutoPause);
        SetSwitch(StartupSwitch, StartupLabel, T("Автозапуск", "Start at login"), startup);
        for (int i = 0; i < _rows.Count; i++)
        {
            var row = _rows[i];
            row.Name.Text = T(Parameters[i].Ru, Parameters[i].En);
            row.Value.Text = $"{row.Slider.Value:0}%";
            AutomationProperties.SetName(row.Slider, row.Name.Text);
        }
        if (!_error)
        {
            Status.Text = _previewOnly ? T("Только предпросмотр", "Preview only")
                : autoPaused ? T("Автопауза на полноэкранном мониторе", "Paused on fullscreen display")
                : T("При закрытии окна SnowFlux останется в трее", "Closing this window keeps SnowFlux in the tray");
        }
        _preview.Update(effect);
    }

    private static void SetSwitch(ToggleButton toggle, TextBlock label, string text, bool enabled)
    {
        label.Text = text;
        toggle.IsChecked = enabled;
        AutomationProperties.SetName(toggle, text.Replace('\n', ' '));
    }

    internal void ReportError(string ru, string en)
    {
        _error = true;
        Status.Foreground = Brushes.LightSalmon;
        Status.Text = _settings.Language == "ru" ? ru : en;
    }

    internal void ClearPreview() => _preview.Clear();
    internal void DisposePreview() => _preview.Dispose();
}
