namespace Sampo.Core.Display;

/// <summary>Rectangle in virtual-desktop pixels.</summary>
public readonly record struct ScreenRect(int Left, int Top, int Right, int Bottom)
{
    public int Width => Right - Left;

    public int Height => Bottom - Top;

    public bool IsPortrait => Height > Width;
}

/// <summary>A connected monitor. <see cref="Id"/> is the stable device path Windows uses.</summary>
public sealed record MonitorInfo(string Id, int Index, ScreenRect Bounds);

/// <summary>How the image is fitted to the screen. Windows applies one setting to every monitor.</summary>
public enum WallpaperFit
{
    Center = 0,
    Tile = 1,
    Stretch = 2,
    Fit = 3,
    Fill = 4,
    Span = 5,
}

/// <summary>Talks to the operating system. Implemented for Windows by <see cref="Windows.DesktopWallpaperBackend"/>.</summary>
public interface IWallpaperBackend
{
    /// <summary>Connected monitors, in Windows order.</summary>
    IReadOnlyList<MonitorInfo> GetMonitors();

    /// <summary>Sets the image on one monitor, or on every monitor when <paramref name="monitorId"/> is null.</summary>
    void SetWallpaper(string? monitorId, string imagePath);

    /// <summary>The image currently shown on a monitor, or null if unknown.</summary>
    string? GetWallpaper(string monitorId);

    void SetFit(WallpaperFit fit);
}
