using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace Sampo.Windows;

/// <summary>An entry of the tray menu. A null <see cref="Text"/> draws a separator.</summary>
public sealed record TrayMenuItem(string? Text, Action? OnClick = null, bool IsDefault = false, bool IsChecked = false)
{
    public static readonly TrayMenuItem Separator = new((string?)null);
}

/// <summary>
/// The icon in the notification area, with Win32 calls only: WinUI 3 has none of its own.
/// Create and use it on the UI thread; its hidden window gets its messages from the thread's message loop.
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class TrayIcon : IDisposable
{
    private const int CallbackMessage = 0x8000 + 1; // WM_APP + 1
    private const uint IconId = 1;
    private const int FirstCommand = 100;
    private const int RetryTimerId = 1;
    private const uint RetryIntervalMs = 1000;
    private const int MaxAddRetries = 60;

    private static int _classCount;

    private readonly NativeMethods.WndProc _wndProc;
    private readonly string _className;
    private readonly uint _taskbarCreated;
    private readonly Action<string>? _log;
    private IntPtr _window;
    private IntPtr _icon;
    private string _toolTip;
    private bool _added;
    private int _addRetries;
    private bool _retryTimerRunning;

    /// <param name="iconPath">A .ico file; the small icon size is taken from it.</param>
    /// <param name="toolTip">Text shown when the pointer rests on the icon.</param>
    /// <param name="log">Optional diagnostic log sink for registration retries.</param>
    public TrayIcon(string iconPath, string toolTip, Action<string>? log = null)
    {
        _toolTip = toolTip;
        _log = log;
        _wndProc = WindowProc;
        _className = $"SampoTray{Environment.ProcessId}_{Interlocked.Increment(ref _classCount)}";
        _taskbarCreated = NativeMethods.RegisterWindowMessage("TaskbarCreated");

        var windowClass = new NativeMethods.WNDCLASSEX
        {
            cbSize = (uint)Marshal.SizeOf<NativeMethods.WNDCLASSEX>(),
            lpfnWndProc = Marshal.GetFunctionPointerForDelegate(_wndProc),
            hInstance = NativeMethods.GetModuleHandle(null),
            lpszClassName = _className,
        };
        if (NativeMethods.RegisterClassEx(ref windowClass) == 0)
        {
            throw new Win32Exception();
        }

        // A hidden top-level window rather than a message-only one: only top-level windows hear "TaskbarCreated",
        // which Explorer broadcasts when it restarts and the icon must be added again.
        _window = NativeMethods.CreateWindowEx(0, _className, "Sampo", 0, 0, 0, 0, 0, IntPtr.Zero, IntPtr.Zero, windowClass.hInstance, IntPtr.Zero);
        if (_window == IntPtr.Zero)
        {
            throw new Win32Exception();
        }

        _icon = NativeMethods.LoadImage(
            IntPtr.Zero,
            iconPath,
            NativeMethods.IMAGE_ICON,
            NativeMethods.GetSystemMetrics(NativeMethods.SM_CXSMICON),
            NativeMethods.GetSystemMetrics(NativeMethods.SM_CYSMICON),
            NativeMethods.LR_LOADFROMFILE);
        if (_icon == IntPtr.Zero)
        {
            _icon = NativeMethods.LoadIcon(IntPtr.Zero, NativeMethods.IDI_APPLICATION);
        }

        Add();
    }

    /// <summary>A left click on the icon.</summary>
    public event EventHandler? Activated;

    /// <summary>Windows Explorer restarted and rebuilt the notification area.</summary>
    public event EventHandler? ShellRestarted;

    /// <summary>Builds the menu each time it opens, so labels follow the language and the pause state.</summary>
    public Func<IReadOnlyList<TrayMenuItem>>? MenuFactory { get; set; }

    public string ToolTip
    {
        get => _toolTip;
        set
        {
            _toolTip = value;
            if (_added)
            {
                var data = CreateData(NativeMethods.NIF_TIP);
                NativeMethods.Shell_NotifyIcon(NativeMethods.NIM_MODIFY, ref data);
            }
        }
    }

    public void Dispose()
    {
        StopRetryTimer();

        if (_added)
        {
            var data = CreateData(0);
            NativeMethods.Shell_NotifyIcon(NativeMethods.NIM_DELETE, ref data);
            _added = false;
        }

        if (_window != IntPtr.Zero)
        {
            NativeMethods.DestroyWindow(_window);
            _window = IntPtr.Zero;
            NativeMethods.UnregisterClass(_className, NativeMethods.GetModuleHandle(null));
        }

        if (_icon != IntPtr.Zero)
        {
            NativeMethods.DestroyIcon(_icon);
            _icon = IntPtr.Zero;
        }
    }

    private void Add(bool resetRetries = true)
    {
        if (resetRetries)
        {
            _addRetries = 0;
        }

        var data = CreateData(NativeMethods.NIF_MESSAGE | NativeMethods.NIF_ICON | NativeMethods.NIF_TIP);
        var error = 0;
        _added = NativeMethods.Shell_NotifyIcon(NativeMethods.NIM_ADD, ref data);
        if (!_added)
        {
            error = Marshal.GetLastWin32Error();
            // Shell_NotifyIcon can return false on an Explorer timeout even when the icon was registered.
            _added = NativeMethods.Shell_NotifyIcon(NativeMethods.NIM_MODIFY, ref data);
        }

        if (_added)
        {
            StopRetryTimer();
            if (_addRetries > 0)
            {
                _log?.Invoke($"Tray icon registered after {_addRetries} " + (_addRetries == 1 ? "retry." : "retries."));
                _addRetries = 0;
            }

            return;
        }

        if (_addRetries == 0)
        {
            _log?.Invoke($"Tray icon registration failed (Win32 error {error}); retrying.");
        }

        if (_addRetries < MaxAddRetries)
        {
            StartRetryTimer();
        }
        else
        {
            StopRetryTimer();
            _log?.Invoke($"Tray icon registration failed after {MaxAddRetries} retries (Win32 error {error}).");
        }
    }

    private void StartRetryTimer()
    {
        if (_retryTimerRunning || _window == IntPtr.Zero)
        {
            return;
        }

        _retryTimerRunning = NativeMethods.SetTimer(_window, new UIntPtr((uint)RetryTimerId), RetryIntervalMs, IntPtr.Zero) != UIntPtr.Zero;
    }

    private void StopRetryTimer()
    {
        if (!_retryTimerRunning)
        {
            return;
        }

        if (_window != IntPtr.Zero)
        {
            NativeMethods.KillTimer(_window, new UIntPtr((uint)RetryTimerId));
        }

        _retryTimerRunning = false;
    }

    private NativeMethods.NOTIFYICONDATA CreateData(uint flags) => new()
    {
        cbSize = (uint)Marshal.SizeOf<NativeMethods.NOTIFYICONDATA>(),
        hWnd = _window,
        uID = IconId,
        uFlags = flags,
        uCallbackMessage = CallbackMessage,
        hIcon = _icon,
        szTip = _toolTip.Length > 127 ? _toolTip[..127] : _toolTip,
        szInfo = string.Empty,
        szInfoTitle = string.Empty,
    };

    private IntPtr WindowProc(IntPtr hwnd, uint message, IntPtr wParam, IntPtr lParam)
    {
        if (message == CallbackMessage)
        {
            switch ((uint)lParam.ToInt64() & 0xFFFF)
            {
                case NativeMethods.WM_LBUTTONUP:
                    Activated?.Invoke(this, EventArgs.Empty);
                    break;
                case NativeMethods.WM_RBUTTONUP:
                    ShowMenu();
                    break;
            }

            return IntPtr.Zero;
        }

        if (message == NativeMethods.WM_TIMER && wParam == (IntPtr)RetryTimerId)
        {
            _addRetries++;
            Add(resetRetries: false);
            return IntPtr.Zero;
        }

        if (message == _taskbarCreated && _taskbarCreated != 0)
        {
            _added = false;
            Add(resetRetries: true);
            ShellRestarted?.Invoke(this, EventArgs.Empty);
            return IntPtr.Zero;
        }

        return NativeMethods.DefWindowProc(hwnd, message, wParam, lParam);
    }

    private void ShowMenu()
    {
        var items = MenuFactory?.Invoke() ?? Array.Empty<TrayMenuItem>();
        if (items.Count == 0)
        {
            return;
        }

        var menu = NativeMethods.CreatePopupMenu();
        try
        {
            for (var i = 0; i < items.Count; i++)
            {
                var item = items[i];
                if (item.Text is null)
                {
                    NativeMethods.AppendMenu(menu, NativeMethods.MF_SEPARATOR, UIntPtr.Zero, null);
                    continue;
                }

                var flags = NativeMethods.MF_STRING | (item.IsChecked ? NativeMethods.MF_CHECKED : 0);
                NativeMethods.AppendMenu(menu, flags, (UIntPtr)(uint)(FirstCommand + i), item.Text);
                if (item.IsDefault)
                {
                    NativeMethods.SetMenuDefaultItem(menu, (uint)(FirstCommand + i), 0);
                }
            }

            NativeMethods.GetCursorPos(out var point);

            // Without this the menu does not close when the user clicks elsewhere.
            NativeMethods.SetForegroundWindow(_window);
            var command = NativeMethods.TrackPopupMenuEx(
                menu,
                NativeMethods.TPM_RETURNCMD | NativeMethods.TPM_RIGHTBUTTON | NativeMethods.TPM_BOTTOMALIGN | NativeMethods.TPM_RIGHTALIGN,
                point.X,
                point.Y,
                _window,
                IntPtr.Zero);
            NativeMethods.PostMessage(_window, NativeMethods.WM_NULL, IntPtr.Zero, IntPtr.Zero);

            var index = command - FirstCommand;
            if (index >= 0 && index < items.Count)
            {
                items[index].OnClick?.Invoke();
            }
        }
        finally
        {
            NativeMethods.DestroyMenu(menu);
        }
    }
}
