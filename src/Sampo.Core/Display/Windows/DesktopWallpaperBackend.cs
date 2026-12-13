using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace Sampo.Core.Display.Windows;

/// <summary>Uses the shell's IDesktopWallpaper COM object (Windows 8 and later), which supports one image per monitor.</summary>
[SupportedOSPlatform("windows")]
public sealed class DesktopWallpaperBackend : IWallpaperBackend, IDisposable
{
    private static readonly Guid DesktopWallpaperClsid = new("C2CF3110-460E-4fc1-B9D0-8A1C0C9CC4BD");

    internal static readonly TimeSpan[] DefaultRetryDelays =
    {
        TimeSpan.Zero,
        TimeSpan.FromMilliseconds(250),
        TimeSpan.FromMilliseconds(500),
        TimeSpan.FromMilliseconds(1000),
    };

    private readonly object _gate = new();
    private readonly Func<IDesktopWallpaper> _factory;
    private readonly Action<IDesktopWallpaper> _release;
    private readonly IReadOnlyList<TimeSpan> _retryDelays;
    private readonly Action<TimeSpan> _delay;
    private readonly Action<string>? _log;
    private IDesktopWallpaper? _com;
    private bool _disposed;

    public DesktopWallpaperBackend(Action<string>? log = null)
        : this(CreateCom, ReleaseComObject, DefaultRetryDelays, Thread.Sleep, log)
    {
    }

    internal DesktopWallpaperBackend(
        Func<IDesktopWallpaper> factory,
        Action<IDesktopWallpaper>? release = null,
        IReadOnlyList<TimeSpan>? retryDelays = null,
        Action<TimeSpan>? delay = null,
        Action<string>? log = null)
    {
        _factory = factory;
        _release = release ?? ReleaseComObject;
        _retryDelays = retryDelays ?? DefaultRetryDelays;
        _delay = delay ?? Thread.Sleep;
        _log = log;
    }

    public IReadOnlyList<MonitorInfo> GetMonitors() => Execute(com =>
    {
        var result = new List<MonitorInfo>();
        var count = com.GetMonitorDevicePathCount();
        for (uint i = 0; i < count; i++)
        {
            string id;
            Rect rect;
            try
            {
                id = com.GetMonitorDevicePathAt(i);
                rect = com.GetMonitorRECT(id);
            }
            catch (COMException ex) when (!IsShellUnavailable(ex))
            {
                // Windows keeps paths of monitors that were unplugged; asking for their rectangle fails.
                continue;
            }

            result.Add(new MonitorInfo(id, result.Count, new ScreenRect(rect.Left, rect.Top, rect.Right, rect.Bottom)));
        }

        return (IReadOnlyList<MonitorInfo>)result;
    });

    public void SetWallpaper(string? monitorId, string imagePath)
    {
        var fullPath = Path.GetFullPath(imagePath);
        Execute(com =>
        {
            // With the desktop background turned off, Windows paints only the background color (black by default),
            // whatever image is set: turn it back on first.
            try
            {
                com.Enable(true);
            }
            catch (COMException ex) when (!IsShellUnavailable(ex))
            {
                // Older shells may refuse; setting the image still works there.
            }

            com.SetWallpaper(monitorId, fullPath);
            return 0;
        });
    }

    public string? GetWallpaper(string monitorId)
    {
        try
        {
            return Execute(com =>
            {
                try
                {
                    var path = com.GetWallpaper(monitorId);
                    return string.IsNullOrEmpty(path) ? null : path;
                }
                catch (COMException ex) when (!IsShellUnavailable(ex))
                {
                    return null;
                }
            });
        }
        catch (COMException)
        {
            return null;
        }
    }

    public void SetFit(WallpaperFit fit) => Execute(com =>
    {
        com.SetPosition(fit);
        return 0;
    });

    /// <summary>Drops the cached COM proxy so the next call connects to the current Explorer shell.</summary>
    public void Reset()
    {
        lock (_gate)
        {
            if (!_disposed)
            {
                ReleaseCom();
            }
        }
    }

    public void Dispose()
    {
        lock (_gate)
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            ReleaseCom();
        }
    }

    internal static bool IsShellUnavailable(COMException ex) => unchecked((uint)ex.HResult) is
        0x800706BA or // RPC_S_SERVER_UNAVAILABLE
        0x800706BE or // RPC_S_CALL_FAILED
        0x800706BF or // RPC_S_CALL_FAILED_DNE
        0x800706B5 or // RPC_S_UNKNOWN_IF
        0x80010001 or // RPC_E_CALL_REJECTED
        0x80010002 or // RPC_E_CALL_CANCELED
        0x80010007 or // RPC_E_SERVER_DIED
        0x80010012 or // RPC_E_SERVER_DIED_DNE
        0x80010105 or // RPC_E_SERVERFAULT
        0x80010108 or // RPC_E_DISCONNECTED
        0x8001010A or // RPC_E_SERVERCALL_RETRYLATER
        0x80080005;   // CO_E_SERVER_EXEC_FAILURE

    private T Execute<T>(Func<IDesktopWallpaper, T> call)
    {
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);

            for (var attempt = 0; ; attempt++)
            {
                try
                {
                    _com ??= _factory();
                    return call(_com);
                }
                catch (Exception ex) when ((ex is COMException com && IsShellUnavailable(com)) || ex is InvalidComObjectException)
                {
                    ReleaseCom();
                    if (attempt >= _retryDelays.Count)
                    {
                        throw;
                    }

                    var wait = _retryDelays[attempt];
                    _log?.Invoke(wait > TimeSpan.Zero
                        ? $"Windows Shell wallpaper call failed (0x{ex.HResult:X8} {ex.Message}); reconnecting in {wait.TotalMilliseconds:0} ms."
                        : $"Windows Shell wallpaper call failed (0x{ex.HResult:X8} {ex.Message}); reconnecting.");
                    if (wait > TimeSpan.Zero)
                    {
                        _delay(wait);
                    }
                }
            }
        }
    }

    private void ReleaseCom()
    {
        var com = _com;
        _com = null;
        if (com is not null)
        {
            _release(com);
        }
    }

    private static IDesktopWallpaper CreateCom()
    {
        var type = Type.GetTypeFromCLSID(DesktopWallpaperClsid, throwOnError: true)!;
        return (IDesktopWallpaper)Activator.CreateInstance(type)!;
    }

    private static void ReleaseComObject(IDesktopWallpaper com)
    {
        if (OperatingSystem.IsWindows() && Marshal.IsComObject(com))
        {
            try
            {
                Marshal.FinalReleaseComObject(com);
            }
            catch (Exception ex) when (ex is COMException or InvalidComObjectException)
            {
                // Proxy is already disconnected from a dead shell process.
            }
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct Rect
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
    internal interface IDesktopWallpaper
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
