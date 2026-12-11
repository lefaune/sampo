using System.Runtime.InteropServices;
using Sampo.Core.Diagnostics;
using Sampo.Core.Display;

namespace Sampo.Core.Tests;

public class DiagnosticsTests
{
    private sealed class Backend : IWallpaperBackend
    {
        public Exception? Fail { get; set; }

        public IReadOnlyList<MonitorInfo> GetMonitors() => Array.Empty<MonitorInfo>();

        public void SetWallpaper(string? monitorId, string imagePath)
        {
            if (Fail is not null)
            {
                throw Fail;
            }
        }

        public string? GetWallpaper(string monitorId) => null;

        public void SetFit(WallpaperFit fit)
        {
        }
    }

    [Fact]
    public void The_log_keeps_lines_and_starts_over_when_too_big()
    {
        using var dir = new TempDir();
        var log = new DiagnosticLog(Path.Combine(dir.Path, "sub", "sampo.log"));

        log.Write("first\nline");
        Assert.EndsWith("first line" + Environment.NewLine, File.ReadAllText(log.Path));

        var big = new string('x', 1000);
        for (var i = 0; i < DiagnosticLog.MaxBytes / 1000 + 5; i++)
        {
            log.Write(big);
        }

        Assert.True(new FileInfo(log.Path).Length <= DiagnosticLog.MaxBytes);
        Assert.True(File.Exists(log.OldPath));
        Assert.Contains("first line", File.ReadAllText(log.OldPath));
    }

    [Fact]
    public void Every_change_and_every_error_from_Windows_is_logged_with_the_file_kind()
    {
        using var dir = new TempDir();
        var image = Path.Combine(dir.Path, "a.jpg");
        File.WriteAllBytes(image, new byte[] { 0xFF, 0xD8, 0xFF, 0xE0, 1, 2, 3 });
        var log = new DiagnosticLog(Path.Combine(dir.Path, "sampo.log"));
        var inner = new Backend();
        var backend = new LoggingWallpaperBackend(inner, log);

        backend.SetWallpaper("monitor-1", image);
        inner.Fail = new COMException("The parameter is incorrect.", unchecked((int)0x80070057));
        Assert.Throws<COMException>(() => backend.SetWallpaper(null, image));

        var lines = File.ReadAllLines(log.Path);
        Assert.Contains($"Wallpaper on monitor-1: {image} (Jpeg, 7 bytes)", lines[0]);
        Assert.Contains("Wallpaper on all monitors failed", lines[1]);
        Assert.Contains("0x80070057", lines[1]);
    }
}
