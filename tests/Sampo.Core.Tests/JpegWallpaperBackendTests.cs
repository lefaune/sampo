using Sampo.Core.Display;

namespace Sampo.Core.Tests;

public class JpegWallpaperBackendTests
{
    private static readonly byte[] Png = { 0x89, (byte)'P', (byte)'N', (byte)'G', 0x0D, 0x0A, 0x1A, 0x0A, 0, 0, 0, 0x0D };
    private static readonly byte[] Jpeg = { 0xFF, 0xD8, 0xFF, 0xE0, 0, 0x10 };

    private sealed class Windows : IWallpaperBackend
    {
        public List<MonitorInfo> Monitors { get; } = new() { new MonitorInfo("m0", 0, new ScreenRect(0, 0, 3840, 2160)) };

        public Dictionary<string, string> Shown { get; } = new();

        public Func<IReadOnlyList<MonitorInfo>>? OnGetMonitors { get; set; }

        public IReadOnlyList<MonitorInfo> GetMonitors() => OnGetMonitors is not null ? OnGetMonitors() : Monitors;

        public void SetWallpaper(string? monitorId, string imagePath)
        {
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

    private sealed class Converter : IJpegConverter
    {
        public List<(string Source, int Width, int Height)> Calls { get; } = new();

        public bool Fail { get; set; }

        public void Convert(string sourcePath, string jpegPath, int coverWidth, int coverHeight)
        {
            if (Fail)
            {
                throw new IOException("codec missing");
            }

            Calls.Add((sourcePath, coverWidth, coverHeight));
            File.WriteAllBytes(jpegPath, Jpeg);
        }
    }

    private static string Write(TempDir dir, string name, byte[] bytes)
    {
        var path = Path.Combine(dir.Path, name);
        File.WriteAllBytes(path, bytes);
        return path;
    }

    [Fact]
    public void A_png_reaches_Windows_as_a_jpeg_sized_to_the_screen_and_is_reported_as_the_png()
    {
        using var dir = new TempDir();
        var png = Write(dir, "render-4k.png", Png);
        var windows = new Windows();
        var converter = new Converter();
        var log = new List<string>();
        var backend = new JpegWallpaperBackend(windows, converter, Path.Combine(dir.Path, "cache"), log.Add);

        backend.SetWallpaper("m0", png);

        Assert.Equal((png, 3840, 2160), Assert.Single(converter.Calls));
        Assert.EndsWith(".jpg", windows.Shown["m0"]);
        Assert.StartsWith(Path.Combine(dir.Path, "cache"), windows.Shown["m0"]);
        Assert.Equal(Jpeg, File.ReadAllBytes(windows.Shown["m0"]));
        Assert.Equal(png, backend.GetWallpaper("m0"));
        Assert.Contains(log, l => l.Contains("Converted to JPEG"));
    }

    [Fact]
    public void A_jpeg_is_given_as_is_and_a_png_is_converted_only_once()
    {
        using var dir = new TempDir();
        var jpg = Write(dir, "photo.jpg", Jpeg);
        var png = Write(dir, "render.png", Png);
        var windows = new Windows();
        var converter = new Converter();
        var backend = new JpegWallpaperBackend(windows, converter, Path.Combine(dir.Path, "cache"));

        backend.SetWallpaper(null, jpg);
        Assert.Equal(jpg, windows.Shown["m0"]);
        Assert.Equal(jpg, backend.GetWallpaper("m0"));

        backend.SetWallpaper(null, png);
        backend.SetWallpaper(null, jpg);
        backend.SetWallpaper(null, png);
        Assert.Single(converter.Calls);
    }

    [Fact]
    public void All_monitors_get_an_image_covering_the_whole_desktop()
    {
        using var dir = new TempDir();
        var png = Write(dir, "wide.png", Png);
        var windows = new Windows();
        windows.Monitors.Add(new MonitorInfo("m1", 1, new ScreenRect(3840, 0, 5760, 1080)));
        var converter = new Converter();
        var backend = new JpegWallpaperBackend(windows, converter, Path.Combine(dir.Path, "cache"));

        backend.SetWallpaper(null, png);
        backend.SetWallpaper("m1", png);

        Assert.Equal(new[] { (png, 5760, 2160), (png, 1920, 1080) }, converter.Calls);
    }

    [Fact]
    public void When_conversion_fails_the_original_is_given_and_the_reason_logged()
    {
        using var dir = new TempDir();
        var png = Write(dir, "render.png", Png);
        var windows = new Windows();
        var log = new List<string>();
        var backend = new JpegWallpaperBackend(windows, new Converter { Fail = true }, Path.Combine(dir.Path, "cache"), log.Add);

        backend.SetWallpaper("m0", png);

        Assert.Equal(png, windows.Shown["m0"]);
        Assert.Contains(log, l => l.Contains("codec missing"));
    }

    [Fact]
    public void Old_converted_files_are_deleted_but_never_the_one_on_screen()
    {
        using var dir = new TempDir();
        var cache = Path.Combine(dir.Path, "cache");
        var windows = new Windows();
        var backend = new JpegWallpaperBackend(windows, new Converter(), cache);
        var first = Write(dir, "first.png", Png);
        backend.SetWallpaper("m0", first);
        var firstJpeg = windows.Shown["m0"];
        File.SetLastWriteTimeUtc(firstJpeg, DateTime.UtcNow.AddDays(-1));

        for (var i = 0; i < JpegWallpaperBackend.KeepRecent + 5; i++)
        {
            backend.SetWallpaper("m0", Write(dir, $"n{i}.png", Png));
        }

        Assert.Equal(JpegWallpaperBackend.KeepRecent, Directory.GetFiles(cache, "*.jpg").Length);
        Assert.Equal(JpegWallpaperBackend.KeepRecent, Directory.GetFiles(cache, "*.source").Length);
        Assert.False(File.Exists(firstJpeg));
        Assert.True(File.Exists(windows.Shown["m0"]));
    }

    [Fact]
    public void A_COM_error_while_pruning_does_not_fail_SetWallpaper()
    {
        using var dir = new TempDir();
        var png = Write(dir, "render.png", Png);
        var calls = 0;
        var windows = new Windows();
        windows.OnGetMonitors = () =>
        {
            calls++;
            if (calls > 1)
            {
                throw new System.Runtime.InteropServices.COMException("The RPC server is unavailable.", unchecked((int)0x800706BA));
            }

            return windows.Monitors;
        };
        var backend = new JpegWallpaperBackend(windows, new Converter(), Path.Combine(dir.Path, "cache"));

        backend.SetWallpaper("m0", png);

        Assert.Equal(2, calls);
        Assert.Equal(png, backend.GetWallpaper("m0"));
    }
}
