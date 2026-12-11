using Sampo.Core.Display;
using Sampo.Core.Engine;
using Sampo.Core.Library;
using Sampo.Core.Selection;
using Sampo.Core.Settings;
using static Sampo.Core.Tests.TestPaths;

namespace Sampo.Core.Tests;

public class MonitorSettingsTests
{
    private sealed class Backend : IWallpaperBackend
    {
        public Backend(int count) =>
            Monitors = Enumerable.Range(0, count).Select(i => new MonitorInfo($"m{i}", i, new ScreenRect(i * 100, 0, (i + 1) * 100, 100))).ToList();

        public List<MonitorInfo> Monitors { get; }

        public Dictionary<string, string> Shown { get; } = new();

        public List<string?> Targets { get; } = new();

        public IReadOnlyList<MonitorInfo> GetMonitors() => Monitors;

        public void SetWallpaper(string? monitorId, string imagePath)
        {
            Targets.Add(monitorId);
            foreach (var m in Monitors.Where(m => monitorId is null || m.Id == monitorId))
            {
                Shown[m.Id] = imagePath;
            }
        }

        public string? GetWallpaper(string monitorId) => Shown.GetValueOrDefault(monitorId);

        public void SetFit(WallpaperFit fit)
        {
        }
    }

    private static (WallpaperEngine Engine, Backend Backend) Create(int monitors, SampoSettings settings, int seed = 3)
    {
        var backend = new Backend(monitors);
        var library = new WallpaperLibrary();
        library.SetImages(Gallery(10, "landscape").Concat(Gallery(10, "portrait")));
        var engine = new WallpaperEngine(backend, library, new WallpaperPicker(new Random(seed)), settings.ToEngineOptions(), fileExists: _ => true);
        return (engine, backend);
    }

    [Fact]
    public void A_monitor_that_does_not_rotate_keeps_its_image()
    {
        var settings = new SampoSettings();
        settings.Monitors.Add(new MonitorSettings { Id = "m1", Rotate = false });
        var (engine, backend) = Create(3, settings.Normalize());
        backend.Shown["m1"] = "kept.jpg";

        var result = engine.Next();

        Assert.Equal(new[] { "m0", "m2" }, result.Select(r => r.MonitorId));
        Assert.Equal("kept.jpg", backend.Shown["m1"]);
    }

    [Fact]
    public void Same_image_on_all_skips_monitors_that_do_not_rotate()
    {
        var settings = new SampoSettings();
        settings.Display.Mode = MultiMonitorMode.SameOnAll;
        settings.Monitors.Add(new MonitorSettings { Id = "m0", Rotate = false });
        var (engine, backend) = Create(3, settings.Normalize());

        var result = engine.Next();

        Assert.Equal(new[] { "m1", "m2" }, result.Select(r => r.MonitorId));
        Assert.Single(result.Select(r => r.ImagePath).Distinct());
        Assert.DoesNotContain(null, backend.Targets);
    }

    [Fact]
    public void Nothing_changes_when_no_monitor_rotates()
    {
        var settings = new SampoSettings();
        settings.Monitors.Add(new MonitorSettings { Id = "m0", Rotate = false });
        settings.Monitors.Add(new MonitorSettings { Id = "m1", Rotate = false });
        var (engine, backend) = Create(2, settings.Normalize());

        Assert.Empty(engine.Next());
        Assert.Empty(backend.Targets);
    }

    [Fact]
    public void Each_monitor_takes_images_from_its_own_folders()
    {
        var settings = new SampoSettings();
        settings.Monitors.Add(new MonitorSettings { Id = "m0", Folders = { P("landscape") } });
        settings.Monitors.Add(new MonitorSettings { Id = "m1", Folders = { P("portrait") } });
        var (engine, _) = Create(2, settings.Normalize());

        for (var round = 0; round < 20; round++)
        {
            var result = engine.Next();
            Assert.StartsWith(P("landscape"), result[0].ImagePath, StringComparison.OrdinalIgnoreCase);
            Assert.StartsWith(P("portrait"), result[1].ImagePath, StringComparison.OrdinalIgnoreCase);
        }
    }

    [Fact]
    public void Two_monitors_on_the_same_folder_still_get_different_images()
    {
        var settings = new SampoSettings();
        settings.Monitors.Add(new MonitorSettings { Id = "m0", Folders = { P("portrait") } });
        settings.Monitors.Add(new MonitorSettings { Id = "m1", Folders = { P("portrait") } });
        var (engine, _) = Create(2, settings.Normalize());

        for (var round = 0; round < 20; round++)
        {
            var result = engine.Next();
            Assert.NotEqual(result[0].ImagePath, result[1].ImagePath);
        }
    }

    [Fact]
    public void A_folder_without_images_falls_back_to_every_folder()
    {
        var settings = new SampoSettings();
        settings.Monitors.Add(new MonitorSettings { Id = "m0", Folders = { P("gone") } });
        var (engine, _) = Create(2, settings.Normalize());

        var result = engine.Next();

        Assert.Equal(2, result.Count);
    }

    [Fact]
    public void NextOn_uses_the_monitor_folders()
    {
        var settings = new SampoSettings();
        settings.Monitors.Add(new MonitorSettings { Id = "m1", Folders = { P("portrait") } });
        var (engine, _) = Create(2, settings.Normalize());

        for (var round = 0; round < 10; round++)
        {
            Assert.StartsWith(P("portrait"), engine.NextOn("m1")!.ImagePath, StringComparison.OrdinalIgnoreCase);
        }
    }

    [Fact]
    public void Normalize_drops_default_and_duplicate_entries_and_unknown_languages()
    {
        var settings = new SampoSettings
        {
            Monitors =
            {
                new MonitorSettings { Id = "a" },
                new MonitorSettings { Id = "" , Rotate = false },
                new MonitorSettings { Id = "b", Rotate = false },
                new MonitorSettings { Id = "b", Folders = { P("x"), P("x") + Path.DirectorySeparatorChar } },
            },
            Ui = { Language = " DE " },
        };

        settings.Normalize();

        var b = Assert.Single(settings.Monitors);
        Assert.Equal("b", b.Id);
        Assert.True(b.Rotate);
        Assert.Equal(new[] { P("x") }, b.Folders);
        Assert.Equal("de", settings.Ui.Language);

        settings.Ui.Language = "klingon";
        Assert.Equal(string.Empty, settings.Normalize().Ui.Language);
    }

    [Fact]
    public void Monitor_and_language_settings_survive_a_save()
    {
        using var dir = new TempDir();
        var store = new SettingsStore(Path.Combine(dir.Path, "settings.json"));
        var settings = new SampoSettings { Ui = { Language = "fr" } };
        settings.Monitors.Add(new MonitorSettings { Id = @"\\?\DISPLAY#1", Rotate = false, Folders = { P("portrait") } });

        store.Save(settings);
        var loaded = store.Load();

        Assert.Equal("fr", loaded.Ui.Language);
        var m = Assert.Single(loaded.Monitors);
        Assert.Equal(@"\\?\DISPLAY#1", m.Id);
        Assert.False(m.Rotate);
        Assert.Equal(new[] { P("portrait") }, m.Folders);
    }
}
