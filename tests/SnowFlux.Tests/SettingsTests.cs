using SnowFlux.Core;

namespace SnowFlux.Tests;

public class SettingsTests
{
    [Fact]
    public void BoundsAndSupportedValuesAreEnforced()
    {
        var options = new SnowSettings { Intensity = -200, Wind = -150, Speed = 999, Fps = 0, Language = "xx" }.Normalize();
        Assert.Equal(0, options.Intensity);
        Assert.Equal(-100, options.Wind);
        Assert.Equal(100, options.Speed);
        Assert.Equal(60, options.Fps);
        Assert.Equal("en", options.Language);
    }

    [Fact]
    public void MissingMalformedAndOverwrittenPreferences()
    {
        var directory = Directory.CreateTempSubdirectory();
        try
        {
            var path = Path.Combine(directory.FullName, "settings.json");
            var store = new SettingsStore(path);
            Assert.Equal(new SnowSettings(), store.Load());
            File.WriteAllText(path, "{");
            Assert.Equal(new SnowSettings(), store.Load());
            var expected = new SnowSettings { Wind = -37, Fps = 90, Language = "ru", Cursor = false };
            store.Save(expected);
            Assert.Equal(expected, store.Load());
            Assert.False(File.Exists(path + ".tmp"));
        }
        finally
        {
            directory.Delete(true);
        }
    }
}
