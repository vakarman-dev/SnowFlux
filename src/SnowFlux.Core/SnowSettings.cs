using System.Globalization;
using System.Text.Json;

namespace SnowFlux.Core;

public sealed record SnowSettings
{
    public int Intensity { get; init; } = 62;
    public int Speed { get; init; } = 45;
    public int Size { get; init; } = 40;
    public int Wind { get; init; } = 20;
    public int Depth { get; init; } = 35;
    public int Melt { get; init; } = 15;
    public int Fps { get; init; } = 60;
    public bool Cursor { get; init; } = true;
    public bool AutoPause { get; init; } = true;
    public string Language { get; init; } =
        CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "ru" ? "ru" : "en";

    public SnowSettings Normalize() => this with
    {
        Intensity = Math.Clamp(Intensity, 0, 100),
        Speed = Math.Clamp(Speed, 0, 100),
        Size = Math.Clamp(Size, 0, 100),
        Wind = Math.Clamp(Wind, -100, 100),
        Depth = Math.Clamp(Depth, 0, 100),
        Melt = Math.Clamp(Melt, 0, 100),
        Fps = Fps is 30 or 60 or 90 or 120 ? Fps : 60,
        Language = Language == "ru" ? "ru" : "en"
    };
}

public sealed class SettingsStore(string path)
{
    public SnowSettings Load()
    {
        try
        {
            return JsonSerializer.Deserialize<SnowSettings>(File.ReadAllText(path))?.Normalize() ?? new();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            return new();
        }
    }

    public void Save(SnowSettings settings)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        string temporary = path + ".tmp";
        File.WriteAllText(temporary, JsonSerializer.Serialize(settings.Normalize()));
        File.Move(temporary, path, overwrite: true);
    }
}
