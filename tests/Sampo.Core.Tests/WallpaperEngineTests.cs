using Sampo.Core.Display;
using Sampo.Core.Engine;
using Sampo.Core.Images;
using Sampo.Core.Library;
using Sampo.Core.Selection;
using static Sampo.Core.Tests.TestPaths;

namespace Sampo.Core.Tests;

public class WallpaperEngineTests
{
    private sealed class FakeBackend : IWallpaperBackend
    {
        public FakeBackend(int monitors)
        {
            Monitors = Enumerable.Range(0, monitors)
                .Select(i => new MonitorInfo($"monitor-{i}", i, new ScreenRect(i * 1920, 0, (i + 1) * 1920, 1080)))
                .ToList();
        }

        public List<MonitorInfo> Monitors { get; }

        public Dictionary<string, string> Shown { get; } = new();

        public List<(string? Monitor, string Image)> Calls { get; } = new();

        public WallpaperFit? Fit { get; private set; }

        public IReadOnlyList<MonitorInfo> GetMonitors() => Monitors;

        public void SetWallpaper(string? monitorId, string imagePath)
        {
            Calls.Add((monitorId, imagePath));
            foreach (var m in Monitors.Where(m => monitorId is null || m.Id == monitorId))
            {
                Shown[m.Id] = imagePath;
            }
        }

        public string? GetWallpaper(string monitorId) => Shown.GetValueOrDefault(monitorId);

        public void SetFit(WallpaperFit fit) => Fit = fit;
    }

    private static (WallpaperEngine Engine, FakeBackend Backend, WallpaperLibrary Library) Create(
        int monitors, int images, MultiMonitorMode mode = MultiMonitorMode.DifferentPerMonitor, Func<string, bool>? exists = null, int seed = 1)
    {
        var backend = new FakeBackend(monitors);
        var library = new WallpaperLibrary();
        library.SetImages(Gallery(images));
        var engine = new WallpaperEngine(
            backend,
            library,
            new WallpaperPicker(new Random(seed)),
            new EngineOptions { Mode = mode, Fit = WallpaperFit.Fit },
            isUsable: exists ?? (_ => true));
        return (engine, backend, library);
    }

    [Fact]
    public void Next_puts_a_different_image_on_each_monitor_and_records_it()
    {
        var (engine, backend, library) = Create(monitors: 3, images: 10);

        var result = engine.Next();

        Assert.Equal(new[] { "monitor-0", "monitor-1", "monitor-2" }, result.Select(r => r.MonitorId));
        Assert.Equal(3, backend.Shown.Values.Distinct().Count());
        Assert.Equal(WallpaperFit.Fit, backend.Fit);
        Assert.Equal(3, library.History.Count);
    }

    [Fact]
    public void Successive_rounds_do_not_repeat_until_the_collection_is_used_up()
    {
        var (engine, _, library) = Create(monitors: 2, images: 10);
        for (var i = 0; i < 5; i++)
        {
            engine.Next();
        }

        Assert.Equal(10, library.History.Select(h => h.ImagePath).Distinct().Count());
    }

    [Fact]
    public void SameOnAll_sets_one_image_for_every_monitor()
    {
        var (engine, backend, _) = Create(monitors: 2, images: 10, MultiMonitorMode.SameOnAll);

        var result = Assert.Single(engine.Next());

        Assert.Equal(WallpaperEngine.AllMonitors, result.MonitorId);
        Assert.Null(Assert.Single(backend.Calls).Monitor);
        Assert.Equal(WallpaperFit.Fit, backend.Fit);
    }

    [Fact]
    public void Span_stretches_one_image_across_monitors()
    {
        var (engine, backend, _) = Create(monitors: 2, images: 10, MultiMonitorMode.Span);
        engine.Next();
        Assert.Equal(WallpaperFit.Span, backend.Fit);
        Assert.Null(Assert.Single(backend.Calls).Monitor);
    }

    [Fact]
    public void Single_monitor_is_addressed_by_its_id()
    {
        var (engine, backend, _) = Create(monitors: 1, images: 10, MultiMonitorMode.SameOnAll);
        Assert.Equal("monitor-0", Assert.Single(engine.Next()).MonitorId);
        Assert.Equal("monitor-0", Assert.Single(backend.Calls).Monitor);
    }

    [Fact]
    public void Next_does_nothing_without_images()
    {
        var (engine, backend, _) = Create(monitors: 2, images: 0);
        Assert.Empty(engine.Next());
        Assert.Empty(backend.Calls);
    }

    [Fact]
    public void Next_does_nothing_when_everything_is_excluded()
    {
        var (engine, backend, library) = Create(monitors: 2, images: 3);
        library.SetFolderExcluded(P("pics"), true);
        Assert.Empty(engine.Next());
        Assert.Empty(backend.Calls);
    }

    [Fact]
    public void Deleted_files_are_skipped()
    {
        var images = Gallery(6);
        var deleted = images.Take(4).ToHashSet(PathComparer.Instance);
        var (engine, backend, _) = Create(monitors: 2, images: 6, exists: p => !deleted.Contains(p));

        engine.Next();

        Assert.Equal(new[] { images[4], images[5] }, backend.Shown.Values.Order(PathComparer.Instance));
    }

    [Fact]
    public void NextOn_changes_one_monitor_without_copying_another()
    {
        var (engine, backend, _) = Create(monitors: 2, images: 3);
        engine.Next();
        var left = backend.Shown["monitor-0"];

        for (var i = 0; i < 20; i++)
        {
            var result = engine.NextOn("monitor-1")!;
            Assert.Equal("monitor-1", result.MonitorId);
            Assert.NotEqual(left, result.ImagePath);
            Assert.Equal(left, backend.Shown["monitor-0"]);
        }
    }

    [Fact]
    public void Show_applies_a_chosen_image()
    {
        var (engine, backend, library) = Create(monitors: 2, images: 3);
        var result = engine.Show(P("pics", "img001.jpg"), "monitor-1");
        Assert.Equal("monitor-1", result.MonitorId);
        Assert.Equal(P("pics", "img001.jpg"), backend.Shown["monitor-1"]);
        Assert.Single(library.History);
    }

    [Fact]
    public void Show_refuses_a_missing_file()
    {
        var (engine, _, _) = Create(monitors: 1, images: 1, exists: _ => false);
        Assert.Throws<FileNotFoundException>(() => engine.Show(P("gone.jpg")));
    }

    [Fact]
    public void Files_Windows_cannot_draw_are_never_sent_and_are_logged()
    {
        using var dir = new TempDir();
        var good = Path.Combine(dir.Path, "good.jpg");
        File.WriteAllBytes(good, new byte[] { 0xFF, 0xD8, 0xFF, 0xE0, 0, 0x10 });
        var heic = Path.Combine(dir.Path, "phone.jpg");
        File.WriteAllBytes(heic, new byte[] { 0, 0, 0, 0x18 }.Concat("ftypheic\0\0\0\0"u8.ToArray()).ToArray());
        var empty = Path.Combine(dir.Path, "empty.png");
        File.WriteAllBytes(empty, Array.Empty<byte>());

        var backend = new FakeBackend(1);
        var library = new WallpaperLibrary();
        library.SetImages(new[] { good, heic, empty }.Select(PathComparer.Normalize).ToList());
        var log = new List<string>();
        var engine = new WallpaperEngine(backend, library, new WallpaperPicker(new Random(3)), log: log.Add);

        for (var i = 0; i < 10; i++)
        {
            engine.Next();
        }

        Assert.All(backend.Calls, c => Assert.Equal(PathComparer.Normalize(good), c.Image));
        Assert.Equal(10, backend.Calls.Count);
        Assert.Equal(2, log.Count);
        Assert.Throws<UnusableImageException>(() => engine.Show(heic));
    }

    [Fact]
    public void A_file_found_unusable_is_tried_again_after_a_rescan()
    {
        var images = Gallery(2);
        var broken = new HashSet<string>(PathComparer.Instance) { images[0] };
        var (engine, backend, _) = Create(monitors: 1, images: 2, exists: p => !broken.Contains(p));
        for (var i = 0; i < 5; i++)
        {
            engine.Next();
        }

        Assert.All(backend.Calls, c => Assert.Equal(images[1], c.Image));

        broken.Clear();
        engine.ForgetUnusable();
        backend.Calls.Clear();
        for (var i = 0; i < 20; i++)
        {
            engine.Next();
        }

        Assert.Contains(backend.Calls, c => c.Image == images[0]);
    }
}
