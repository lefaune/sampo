using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace Sampo.Core.Display.Windows;

/// <summary>Uses the shell's IDesktopWallpaper COM object (Windows 8 and later), which supports one image per monitor.</summary>
[SupportedOSPlatform("windows")]
public sealed class DesktopWallpaperBackend : IWallpaperBackend, IDisposable
{
    private IDesktopWallpaper? _com;

    public DesktopWallpaperBackend()
    {
        var type = Type.GetTypeFromCLSID(new Guid("C2CF3110-460E-4fc1-B9D0-8A1C0C9CC4BD"), throwOnError: true)!;
        _com = (IDesktopWallpaper)Activator.CreateInstance(type)!;
    }

    private IDesktopWallpaper Com => _com ?? throw new ObjectDisposedException(nameof(DesktopWallpaperBackend));

    public IReadOnlyList<MonitorInfo> GetMonitors()
    {
        var result = new List<MonitorInfo>();
        var count = Com.GetMonitorDevicePathCount();
        for (uint i = 0; i < count; i++)
        {
            string id;
            Rect rect;
            try
            {
                id = Com.GetMonitorDevicePathAt(i);
                rect = Com.GetMonitorRECT(id);
            }
            catch (COMException)
            {
                // Windows keeps paths of monitors that were unplugged; asking for their rectangle fails.
                continue;
            }

            result.Add(new MonitorInfo(id, result.Count, new ScreenRect(rect.Left, rect.Top, rect.Right, rect.Bottom)));
        }

        return result;
    }

    public void SetWallpaper(string? monitorId, string imagePath)
    {
        // With the desktop background turned off, Windows paints only the background color (black by default),
        // whatever image is set: turn it back on first.
        try
        {
            Com.Enable(true);
        }
        catch (COMException)
        {
            // Older shells may refuse; setting the image still works there.
        }

        Com.SetWallpaper(monitorId, Path.GetFullPath(imagePath));
    }

    public string? GetWallpaper(string monitorId)
    {
        try
        {
            var path = Com.GetWallpaper(monitorId);
            return string.IsNullOrEmpty(path) ? null : path;
        }
        catch (COMException)
        {
            return null;
        }
    }

    public void SetFit(WallpaperFit fit) => Com.SetPosition(fit);

    public void Dispose()
    {
        if (_com is not null)
        {
            Marshal.ReleaseComObject(_com);
            _com = null;
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Rect
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    // Method order must match shobjidl_core.h exactly.
    [ComImport]
    [Guid("B92B56A9-8B55-4E14-9A89-0199BBB6F93B")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IDesktopWallpaper
    {
        void SetWallpaper([MarshalAs(UnmanagedType.LPWStr)] string? monitorId, [MarshalAs(UnmanagedType.LPWStr)] string wallpaper);

        [return: MarshalAs(UnmanagedType.LPWStr)]
        string GetWallpaper([MarshalAs(UnmanagedType.LPWStr)] string? monitorId);

        [return: MarshalAs(UnmanagedType.LPWStr)]
        string GetMonitorDevicePathAt(uint monitorIndex);

        uint GetMonitorDevicePathCount();

        Rect GetMonitorRECT([MarshalAs(UnmanagedType.LPWStr)] string monitorId);

        void SetBackgroundColor(uint color);

        uint GetBackgroundColor();

        void SetPosition(WallpaperFit position);

        WallpaperFit GetPosition();

        void SetSlideshow(IntPtr items);

        IntPtr GetSlideshow();

        void SetSlideshowOptions(uint options, uint slideshowTick);

        void GetSlideshowOptions(out uint options, out uint slideshowTick);

        void AdvanceSlideshow([MarshalAs(UnmanagedType.LPWStr)] string? monitorId, int direction);

        uint GetStatus();

        void Enable([MarshalAs(UnmanagedType.Bool)] bool enable);
    }
}
