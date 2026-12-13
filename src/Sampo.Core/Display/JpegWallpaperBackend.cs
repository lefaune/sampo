using System.Security.Cryptography;
using System.Text;
using Sampo.Core.Images;

namespace Sampo.Core.Display;

/// <summary>Writes an image as a JPEG file, made no larger than needed to cover the given size.</summary>
public interface IJpegConverter
{
    void Convert(string sourcePath, string jpegPath, int coverWidth, int coverHeight);
}

/// <summary>
/// Gives Windows a JPEG sized to the screen instead of a PNG, TIFF, BMP, GIF or WebP file.
/// Windows 11 paints the desktop black, without any error, for some large PNG files (4K screenshots and renders are
/// typical); a JPEG at screen size always shows. Converted files are kept in a cache folder, each with a .source file
/// naming the original, so <see cref="GetWallpaper"/> still answers with the user's image.
/// </summary>
public sealed class JpegWallpaperBackend : IWallpaperBackend
{
    /// <summary>Converted files kept besides those on screen, so going back in the history does not convert again.</summary>
    public const int KeepRecent = 20;

    private const string SourceExtension = ".source";

    private readonly IWallpaperBackend _inner;
    private readonly IJpegConverter _converter;
    private readonly string _cacheFolder;
    private readonly Action<string>? _log;

    public JpegWallpaperBackend(IWallpaperBackend inner, IJpegConverter converter, string cacheFolder, Action<string>? log = null)
    {
        _inner = inner;
        _converter = converter;
        _cacheFolder = Path.GetFullPath(cacheFolder);
        _log = log;
    }

    /// <summary>%LOCALAPPDATA%\Sampo\wallpapers.</summary>
    public static string DefaultCacheFolder =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Sampo", "wallpapers");

    public IReadOnlyList<MonitorInfo> GetMonitors() => _inner.GetMonitors();

    public void SetFit(WallpaperFit fit) => _inner.SetFit(fit);

    public void SetWallpaper(string? monitorId, string imagePath)
    {
        _inner.SetWallpaper(monitorId, Prepare(monitorId, imagePath));
        Prune();
    }

    public string? GetWallpaper(string monitorId)
    {
        var shown = _inner.GetWallpaper(monitorId);
        if (shown is null || !IsInCache(shown))
        {
            return shown;
        }

        try
        {
            var source = File.ReadAllText(Path.ChangeExtension(shown, SourceExtension)).Trim();
            return source.Length > 0 ? source : shown;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return shown;
        }
    }

    /// <summary>The file to hand to Windows: the image itself when it is a JPEG, otherwise a converted copy.</summary>
    private string Prepare(string? monitorId, string imagePath)
    {
        if (ImageFile.Detect(imagePath) is ImageKind.Jpeg or ImageKind.Unknown)
        {
            return imagePath;
        }

        var (width, height) = TargetSize(monitorId);
        var full = Path.GetFullPath(imagePath);
        string jpeg;
        try
        {
            var info = new FileInfo(full);
            jpeg = Path.Combine(_cacheFolder, Key(full, info.Length, info.LastWriteTimeUtc, width, height) + ".jpg");
            if (File.Exists(jpeg))
            {
                File.SetLastWriteTimeUtc(jpeg, DateTime.UtcNow);
                return jpeg;
            }

            Directory.CreateDirectory(_cacheFolder);
            var temporary = jpeg + ".tmp";
            _converter.Convert(full, temporary, width, height);
            File.WriteAllText(Path.ChangeExtension(jpeg, SourceExtension), full);
            File.Move(temporary, jpeg, overwrite: true);
        }
        catch (Exception ex)
        {
            // Better the original than nothing: Windows may still manage it.
            _log?.Invoke($"Could not convert {full} to JPEG, given as is: {ex.GetType().Name} 0x{ex.HResult:X8} {ex.Message}");
            return imagePath;
        }

        _log?.Invoke($"Converted to JPEG at most {width}×{height}: {full} -> {jpeg}");
        return jpeg;
    }

    /// <summary>The monitor's size, or for all monitors the box around them (it also covers span mode).</summary>
    private (int Width, int Height) TargetSize(string? monitorId)
    {
        var monitors = _inner.GetMonitors();
        var chosen = monitors.Where(m => monitorId is null || m.Id == monitorId).ToList();
        if (chosen.Count == 0)
        {
            chosen = monitors.ToList();
        }

        if (chosen.Count == 0)
        {
            return (3840, 2160);
        }

        var width = chosen.Max(m => m.Bounds.Right) - chosen.Min(m => m.Bounds.Left);
        var height = chosen.Max(m => m.Bounds.Bottom) - chosen.Min(m => m.Bounds.Top);
        return (Math.Max(width, 1), Math.Max(height, 1));
    }

    private bool IsInCache(string path)
    {
        try
        {
            return string.Equals(Path.GetDirectoryName(Path.GetFullPath(path)), _cacheFolder, StringComparison.OrdinalIgnoreCase);
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return false;
        }
    }

    /// <summary>Deletes old converted files, never one that a monitor shows.</summary>
    private void Prune()
    {
        try
        {
            if (!Directory.Exists(_cacheFolder))
            {
                return;
            }

            var shown = _inner.GetMonitors()
                .Select(m => _inner.GetWallpaper(m.Id))
                .OfType<string>()
                .ToHashSet(PathComparer.Instance);
            var old = new DirectoryInfo(_cacheFolder).GetFiles("*.jpg")
                .OrderByDescending(f => f.LastWriteTimeUtc)
                .Skip(KeepRecent)
                .Where(f => !shown.Contains(f.FullName));
            foreach (var file in old)
            {
                file.Delete();
                File.Delete(Path.ChangeExtension(file.FullName, SourceExtension));
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Runtime.InteropServices.COMException)
        {
            // Tried again after the next change.
        }
    }

    private static string Key(string path, long length, DateTime written, int width, int height)
    {
        var text = $"{path.ToUpperInvariant()}|{length}|{written.Ticks}|{width}x{height}";
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text)))[..20].ToLowerInvariant();
    }
}
