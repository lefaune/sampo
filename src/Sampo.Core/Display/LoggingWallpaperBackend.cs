using Sampo.Core.Diagnostics;
using Sampo.Core.Images;

namespace Sampo.Core.Display;

/// <summary>Writes every change sent to Windows, and every error it returns, to the diagnostic log.</summary>
public sealed class LoggingWallpaperBackend : IWallpaperBackend
{
    private readonly IWallpaperBackend _inner;
    private readonly DiagnosticLog _log;

    public LoggingWallpaperBackend(IWallpaperBackend inner, DiagnosticLog log)
    {
        _inner = inner;
        _log = log;
    }

    public IReadOnlyList<MonitorInfo> GetMonitors()
    {
        try
        {
            return _inner.GetMonitors();
        }
        catch (Exception ex)
        {
            _log.Write($"GetMonitors failed: {Describe(ex)}");
            throw;
        }
    }

    public void SetWallpaper(string? monitorId, string imagePath)
    {
        var target = monitorId ?? "all monitors";
        string details;
        try
        {
            var size = new FileInfo(imagePath).Length;
            details = $"{ImageFile.Detect(imagePath)}, {size:N0} bytes";
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            details = "unreadable";
        }

        try
        {
            _inner.SetWallpaper(monitorId, imagePath);
            _log.Write($"Wallpaper on {target}: {imagePath} ({details})");
        }
        catch (Exception ex)
        {
            _log.Write($"Wallpaper on {target} failed: {imagePath} ({details}): {Describe(ex)}");
            throw;
        }
    }

    public string? GetWallpaper(string monitorId) => _inner.GetWallpaper(monitorId);

    public void SetFit(WallpaperFit fit)
    {
        try
        {
            _inner.SetFit(fit);
        }
        catch (Exception ex)
        {
            _log.Write($"Fit {fit} failed: {Describe(ex)}");
            throw;
        }
    }

    private static string Describe(Exception ex) => $"{ex.GetType().Name} 0x{ex.HResult:X8} {ex.Message}";
}
