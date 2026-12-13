// Tests exercise DesktopWallpaperBackend's connection lifecycle using an in-memory fake COM server on any OS.
#pragma warning disable CA1416

using System.Runtime.InteropServices;
using Sampo.Core.Display;
using Sampo.Core.Display.Windows;

namespace Sampo.Core.Tests;

public class DesktopWallpaperBackendTests
{
    private const int RpcServerUnavailable = unchecked((int)0x800706BA);
    private const int RpcDisconnected = unchecked((int)0x80010108);
    private const int CoServerExecFailure = unchecked((int)0x80080005);
    private const int InvalidArg = unchecked((int)0x80070057);
    private const int UnspecifiedFail = unchecked((int)0x80004005);

    private sealed class FakeShell : DesktopWallpaperBackend.IDesktopWallpaper
    {
        public List<(string Id, DesktopWallpaperBackend.Rect Rect)> Monitors { get; } = new()
        {
            ("m0", new DesktopWallpaperBackend.Rect { Left = 0, Top = 0, Right = 1920, Bottom = 1080 }),
        };

        public HashSet<string> DisconnectedMonitorRectIds { get; } = new();

        public Dictionary<string, string> Wallpapers { get; } = new();

        public WallpaperFit Fit { get; private set; } = WallpaperFit.Fill;

        public Func<int, string>? OnGetMonitorDevicePathAt { get; set; }

        public Func<string, DesktopWallpaperBackend.Rect>? OnGetMonitorRect { get; set; }

        public Action<bool>? OnEnable { get; set; }

        public Action<string?, string>? OnSetWallpaper { get; set; }

        public Func<string?, string>? OnGetWallpaper { get; set; }

        public Action<WallpaperFit>? OnSetPosition { get; set; }

        public void SetWallpaper(string? monitorId, string wallpaper)
        {
            OnSetWallpaper?.Invoke(monitorId, wallpaper);
            if (monitorId is null)
            {
                foreach (var (id, _) in Monitors)
                {
                    Wallpapers[id] = wallpaper;
                }
            }
            else
            {
                Wallpapers[monitorId] = wallpaper;
            }
        }

        public string GetWallpaper(string? monitorId)
        {
            if (OnGetWallpaper is not null)
            {
                return OnGetWallpaper(monitorId);
            }

            return monitorId is not null && Wallpapers.TryGetValue(monitorId, out var path) ? path : string.Empty;
        }

        public string GetMonitorDevicePathAt(uint monitorIndex)
        {
            if (OnGetMonitorDevicePathAt is not null)
            {
                return OnGetMonitorDevicePathAt((int)monitorIndex);
            }

            return Monitors[(int)monitorIndex].Id;
        }

        public uint GetMonitorDevicePathCount() => (uint)Monitors.Count;

        public DesktopWallpaperBackend.Rect GetMonitorRECT(string monitorId)
        {
            if (OnGetMonitorRect is not null)
            {
                return OnGetMonitorRect(monitorId);
            }

            if (DisconnectedMonitorRectIds.Contains(monitorId))
            {
                throw new COMException("Unplugged monitor", UnspecifiedFail);
            }

            return Monitors.Single(m => m.Id == monitorId).Rect;
        }

        public void SetBackgroundColor(uint color)
        {
        }

        public uint GetBackgroundColor() => 0;

        public void SetPosition(WallpaperFit position)
        {
            OnSetPosition?.Invoke(position);
            Fit = position;
        }

        public WallpaperFit GetPosition() => Fit;

        public void SetSlideshow(IntPtr items)
        {
        }

        public IntPtr GetSlideshow() => IntPtr.Zero;

        public void SetSlideshowOptions(uint options, uint slideshowTick)
        {
        }

        public void GetSlideshowOptions(out uint options, out uint slideshowTick)
        {
            options = 0;
            slideshowTick = 0;
        }

        public void AdvanceSlideshow(string? monitorId, int direction)
        {
        }

        public uint GetStatus() => 0;

        public void Enable(bool enable) => OnEnable?.Invoke(enable);
    }

    private static COMException Rpc(int hresult, string message = "The RPC server is unavailable.") => new(message, hresult);

    [Fact]
    public void Constructor_does_not_connect_until_first_use()
    {
        var created = 0;
        var shell = new FakeShell();
        using var backend = new DesktopWallpaperBackend(() =>
        {
            created++;
            return shell;
        });

        Assert.Equal(0, created);

        var monitors = backend.GetMonitors();
        Assert.Equal(1, created);
        Assert.Single(monitors);
    }

    [Theory]
    [InlineData(RpcServerUnavailable)]
    [InlineData(RpcDisconnected)]
    public void Reconnects_immediately_when_Explorer_restarted(int hresult)
    {
        var dead = new FakeShell
        {
            OnGetMonitorDevicePathAt = _ => throw Rpc(hresult),
            OnSetWallpaper = (_, _) => throw Rpc(hresult),
            OnGetWallpaper = _ => throw Rpc(hresult),
            OnSetPosition = _ => throw Rpc(hresult),
        };
        var live = new FakeShell();
        var queue = new Queue<DesktopWallpaperBackend.IDesktopWallpaper>(new DesktopWallpaperBackend.IDesktopWallpaper[]
        {
            dead, live,
            dead, live,
            dead, live,
            dead, live,
        });
        var released = new List<DesktopWallpaperBackend.IDesktopWallpaper>();
        var delays = new List<TimeSpan>();
        var log = new List<string>();

        using var backend = new DesktopWallpaperBackend(
            () => queue.Dequeue(),
            released.Add,
            DesktopWallpaperBackend.DefaultRetryDelays,
            delays.Add,
            log.Add);

        Assert.Equal(TimeSpan.Zero, DesktopWallpaperBackend.DefaultRetryDelays[0]);

        // GetMonitors
        var monitors = backend.GetMonitors();
        Assert.Single(monitors);
        Assert.Equal(new[] { dead }, released);
        Assert.Empty(delays);

        // Reset back to dead proxy to exercise SetWallpaper
        backend.Reset();
        var image = Path.GetFullPath("test-image.jpg");
        backend.SetWallpaper("m0", image);
        Assert.Equal(image, live.Wallpapers["m0"]);

        // Reset back to dead proxy to exercise GetWallpaper
        backend.Reset();
        Assert.Equal(image, backend.GetWallpaper("m0"));

        // Reset back to dead proxy to exercise SetFit
        backend.Reset();
        backend.SetFit(WallpaperFit.Fit);
        Assert.Equal(WallpaperFit.Fit, live.Fit);

        Assert.Empty(delays);
        Assert.Equal(4, released.Count(r => ReferenceEquals(r, dead)));
        Assert.Equal(4, log.Count);
        Assert.All(log, line => Assert.Contains($"0x{hresult:X8}", line));
    }

    [Fact]
    public void Retries_with_backoff_while_Explorer_is_restarting()
    {
        var attempt = 0;
        var live = new FakeShell();
        var delays = new List<TimeSpan>();
        var log = new List<string>();
        var released = new List<DesktopWallpaperBackend.IDesktopWallpaper>();

        using var backend = new DesktopWallpaperBackend(
            () =>
            {
                attempt++;
                return attempt switch
                {
                    1 => new FakeShell { OnSetWallpaper = (_, _) => throw Rpc(RpcServerUnavailable) },
                    2 => throw Rpc(CoServerExecFailure, "Server execution failed"),
                    3 => new FakeShell { OnSetWallpaper = (_, _) => throw Rpc(RpcServerUnavailable) },
                    4 => throw Rpc(RpcServerUnavailable),
                    _ => live,
                };
            },
            released.Add,
            DesktopWallpaperBackend.DefaultRetryDelays,
            delays.Add,
            log.Add);

        var image = Path.GetFullPath("pic.jpg");
        backend.SetWallpaper("m0", image);

        Assert.Equal(image, live.Wallpapers["m0"]);
        Assert.Equal(new[] { TimeSpan.FromMilliseconds(250), TimeSpan.FromMilliseconds(500), TimeSpan.FromMilliseconds(1000) }, delays);
        Assert.Equal(2, released.Count);
        Assert.Equal(4, log.Count);
        Assert.Contains(log, l => l.Contains("0x80080005"));
    }

    [Fact]
    public void Non_rpc_com_errors_are_not_retried()
    {
        var created = 0;
        var released = 0;
        var shell = new FakeShell { OnSetWallpaper = (_, _) => throw new COMException("The parameter is incorrect.", InvalidArg) };
        using var backend = new DesktopWallpaperBackend(
            () =>
            {
                created++;
                return shell;
            },
            _ => released++);

        var ex = Assert.Throws<COMException>(() => backend.SetWallpaper("m0", "pic.jpg"));
        Assert.Equal(InvalidArg, ex.HResult);
        Assert.Equal(1, created);
        Assert.Equal(0, released);
    }

    [Fact]
    public void GetMonitors_skips_unplugged_monitors_but_reconnects_on_rpc_error_mid_loop()
    {
        var dead = new FakeShell();
        dead.Monitors.Add(("m1", new DesktopWallpaperBackend.Rect { Left = 1920, Top = 0, Right = 3840, Bottom = 1080 }));
        dead.OnGetMonitorRect = id => id == "m0"
            ? throw new COMException("Unplugged", UnspecifiedFail)
            : throw Rpc(RpcServerUnavailable);

        var live = new FakeShell();
        live.Monitors.Add(("m1", new DesktopWallpaperBackend.Rect { Left = 1920, Top = 0, Right = 3840, Bottom = 1080 }));
        live.DisconnectedMonitorRectIds.Add("m0");

        var queue = new Queue<DesktopWallpaperBackend.IDesktopWallpaper>(new DesktopWallpaperBackend.IDesktopWallpaper[] { dead, live });
        using var backend = new DesktopWallpaperBackend(() => queue.Dequeue(), retryDelays: new[] { TimeSpan.Zero }, delay: _ => { });

        var monitors = backend.GetMonitors();

        var only = Assert.Single(monitors);
        Assert.Equal("m1", only.Id);
        Assert.Equal(0, only.Index);
    }

    [Fact]
    public void SetWallpaper_ignores_non_rpc_Enable_error_but_reconnects_when_Enable_hits_rpc_error()
    {
        var dead = new FakeShell { OnEnable = _ => throw Rpc(RpcServerUnavailable) };
        var live = new FakeShell { OnEnable = _ => throw new COMException("Not supported", UnspecifiedFail) };
        var queue = new Queue<DesktopWallpaperBackend.IDesktopWallpaper>(new DesktopWallpaperBackend.IDesktopWallpaper[] { dead, live });
        var released = new List<DesktopWallpaperBackend.IDesktopWallpaper>();

        using var backend = new DesktopWallpaperBackend(() => queue.Dequeue(), released.Add, new[] { TimeSpan.Zero }, _ => { });

        var image = Path.GetFullPath("pic.jpg");
        backend.SetWallpaper("m0", image);

        Assert.Equal(new[] { dead }, released);
        Assert.Equal(image, live.Wallpapers["m0"]);
    }

    [Fact]
    public void GetWallpaper_returns_null_on_non_rpc_error_and_after_retries_exhausted()
    {
        var nonRpc = new FakeShell { OnGetWallpaper = _ => throw new COMException("Missing", UnspecifiedFail) };
        var createdNonRpc = 0;
        using var backendNonRpc = new DesktopWallpaperBackend(() =>
        {
            createdNonRpc++;
            return nonRpc;
        });
        Assert.Null(backendNonRpc.GetWallpaper("m0"));
        Assert.Equal(1, createdNonRpc);

        var alwaysRpc = new FakeShell { OnGetWallpaper = _ => throw Rpc(RpcServerUnavailable) };
        var createdRpc = 0;
        using var backendRpc = new DesktopWallpaperBackend(
            () =>
            {
                createdRpc++;
                return alwaysRpc;
            },
            retryDelays: new[] { TimeSpan.Zero, TimeSpan.Zero },
            delay: _ => { });

        Assert.Null(backendRpc.GetWallpaper("m0"));
        Assert.Equal(3, createdRpc);
    }

    [Fact]
    public void Exhausted_retries_throw_and_leave_proxy_cleared_for_later_recovery()
    {
        var attempt = 0;
        var live = new FakeShell();
        var released = 0;

        using var backend = new DesktopWallpaperBackend(
            () =>
            {
                attempt++;
                return attempt <= 2
                    ? new FakeShell { OnSetWallpaper = (_, _) => throw Rpc(RpcServerUnavailable) }
                    : live;
            },
            _ => released++,
            new[] { TimeSpan.Zero },
            _ => { });

        var ex = Assert.Throws<COMException>(() => backend.SetWallpaper("m0", "first.jpg"));
        Assert.Equal(RpcServerUnavailable, ex.HResult);
        Assert.Equal(2, released);

        var second = Path.GetFullPath("second.jpg");
        backend.SetWallpaper("m0", second);
        Assert.Equal(second, live.Wallpapers["m0"]);
        Assert.Equal(3, attempt);
    }

    [Fact]
    public void Reset_drops_cached_proxy_and_reconnects_on_next_call()
    {
        var first = new FakeShell();
        var second = new FakeShell();
        var queue = new Queue<DesktopWallpaperBackend.IDesktopWallpaper>(new DesktopWallpaperBackend.IDesktopWallpaper[] { first, second });
        var released = new List<DesktopWallpaperBackend.IDesktopWallpaper>();

        using var backend = new DesktopWallpaperBackend(() => queue.Dequeue(), released.Add);

        backend.Reset();
        Assert.Empty(released);

        backend.GetMonitors();
        backend.Reset();
        Assert.Equal(new[] { first }, released);

        var image = Path.GetFullPath("pic.jpg");
        backend.SetWallpaper("m0", image);
        Assert.Equal(image, second.Wallpapers["m0"]);
        Assert.False(first.Wallpapers.ContainsKey("m0"));
    }

    [Fact]
    public void Dispose_releases_proxy_and_subsequent_calls_throw_ObjectDisposedException()
    {
        var shell = new FakeShell();
        var released = 0;
        var backend = new DesktopWallpaperBackend(() => shell, _ => released++);

        backend.GetMonitors();
        backend.Dispose();
        backend.Dispose();
        backend.Reset();

        Assert.Equal(1, released);
        Assert.Throws<ObjectDisposedException>(() => backend.GetMonitors());
        Assert.Throws<ObjectDisposedException>(() => backend.SetWallpaper("m0", "pic.jpg"));
        Assert.Throws<ObjectDisposedException>(() => backend.GetWallpaper("m0"));
        Assert.Throws<ObjectDisposedException>(() => backend.SetFit(WallpaperFit.Fill));
    }
}
