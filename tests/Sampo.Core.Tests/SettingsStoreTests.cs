using Sampo.Core.Display;
using Sampo.Core.Engine;
using Sampo.Core.Settings;

namespace Sampo.Core.Tests;

public class SettingsStoreTests
{
    [Fact]
    public void Defaults_when_there_is_no_file()
    {
        using var dir = new TempDir();
        var settings = new SettingsStore(Path.Combine(dir.Path, "settings.json")).Load();
        Assert.Equal(RotationMode.Interval, settings.Rotation.Mode);
        Assert.Equal(TimeSpan.FromMinutes(30), settings.Rotation.Interval);
        Assert.True(settings.Triggers.OnLogon);
        Assert.Equal(MultiMonitorMode.DifferentPerMonitor, settings.Display.Mode);
    }

    [Fact]
    public void Saves_and_loads_everything()
    {
        using var dir = new TempDir();
        var store = new SettingsStore(Path.Combine(dir.Path, "nested", "settings.json"));
        var settings = new SampoSettings();
        settings.Rotation.Mode = RotationMode.Random;
        settings.Rotation.RandomMin = TimeSpan.FromMinutes(5);
        settings.Rotation.RandomMax = TimeSpan.FromHours(2);
        settings.Rotation.Paused = true;
        settings.Triggers.OnUnlock = true;
        settings.Triggers.TimesOfDay = new List<TimeOnly> { new(19, 0), new(7, 30) };
        settings.Display.Mode = MultiMonitorMode.SameOnAll;
        settings.Display.Fit = WallpaperFit.Fit;

        store.Save(settings);
        var loaded = store.Load();

        Assert.Equal(RotationMode.Random, loaded.Rotation.Mode);
        Assert.Equal(TimeSpan.FromMinutes(5), loaded.Rotation.RandomMin);
        Assert.Equal(TimeSpan.FromHours(2), loaded.Rotation.RandomMax);
        Assert.True(loaded.Rotation.Paused);
        Assert.True(loaded.Triggers.OnUnlock);
        Assert.Equal(new[] { new TimeOnly(7, 30), new TimeOnly(19, 0) }, loaded.Triggers.TimesOfDay);
        Assert.Equal(MultiMonitorMode.SameOnAll, loaded.Display.Mode);
        Assert.Equal(WallpaperFit.Fit, loaded.Display.Fit);
        Assert.False(File.Exists(store.FilePath + ".tmp"));
    }

    [Fact]
    public void File_is_readable_by_hand()
    {
        using var dir = new TempDir();
        var store = new SettingsStore(Path.Combine(dir.Path, "settings.json"));
        var settings = new SampoSettings();
        settings.Triggers.TimesOfDay.Add(new TimeOnly(7, 30));
        settings.Display.Mode = MultiMonitorMode.SameOnAll;
        store.Save(settings);

        var text = File.ReadAllText(store.FilePath);
        Assert.Contains("\"07:30\"", text);
        Assert.Contains("\"sameOnAll\"", text);
        Assert.Contains("\"interval\": \"00:30:00\"", text);
    }

    [Fact]
    public void Hand_edited_values_are_put_back_in_range()
    {
        using var dir = new TempDir();
        var file = Path.Combine(dir.Path, "settings.json");
        File.WriteAllText(file, """
            {
              // comments are allowed
              "rotation": { "mode": "random", "interval": "00:00:01", "randomMin": "02:00:00", "randomMax": "00:10:00" },
              "triggers": { "timesOfDay": ["9:00", "09:00", "08:15"] },
              "display": { "mode": "span" },
            }
            """);

        var settings = new SettingsStore(file).Load();

        Assert.Equal(SampoSettings.MinimumDelay, settings.Rotation.Interval);
        Assert.Equal(TimeSpan.FromMinutes(10), settings.Rotation.RandomMin);
        Assert.Equal(TimeSpan.FromHours(2), settings.Rotation.RandomMax);
        Assert.Equal(new[] { new TimeOnly(8, 15), new TimeOnly(9, 0) }, settings.Triggers.TimesOfDay);
        Assert.Equal(MultiMonitorMode.Span, settings.Display.Mode);
        Assert.NotNull(settings.Display);
    }

    [Fact]
    public void Missing_sections_get_defaults()
    {
        using var dir = new TempDir();
        var file = Path.Combine(dir.Path, "settings.json");
        File.WriteAllText(file, """{ "rotation": null }""");
        var settings = new SettingsStore(file).Load();
        Assert.Equal(TimeSpan.FromMinutes(30), settings.Rotation.Interval);
        Assert.NotNull(settings.Triggers.TimesOfDay);
    }

    [Theory]
    [InlineData("{ not json")]
    [InlineData("""{ "triggers": { "timesOfDay": ["25:00"] } }""")]
    [InlineData("""{ "rotation": { "mode": "sometimes" } }""")]
    public void Unreadable_files_are_reported(string content)
    {
        using var dir = new TempDir();
        var file = Path.Combine(dir.Path, "settings.json");
        File.WriteAllText(file, content);
        Assert.Throws<InvalidDataException>(() => new SettingsStore(file).Load());
    }

    [Fact]
    public void Engine_options_follow_display_settings()
    {
        var settings = new SampoSettings();
        settings.Display.Mode = MultiMonitorMode.SameOnAll;
        settings.Display.Fit = WallpaperFit.Center;
        var options = settings.ToEngineOptions();
        Assert.Equal(MultiMonitorMode.SameOnAll, options.Mode);
        Assert.Equal(WallpaperFit.Center, options.Fit);
    }

    [Theory]
    [InlineData("dark", "dark")]
    [InlineData(" Light ", "light")]
    [InlineData("purple", "")]
    public void Unknown_themes_follow_windows(string written, string expected)
    {
        using var dir = new TempDir();
        var file = Path.Combine(dir.Path, "settings.json");
        File.WriteAllText(file, $$"""{ "ui": { "theme": "{{written}}" } }""");
        Assert.Equal(expected, new SettingsStore(file).Load().Ui.Theme);
    }
}
