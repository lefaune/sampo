using System.Runtime.Versioning;
using Microsoft.Win32;

namespace Sampo.Core.Scheduling.Windows;

/// <summary>Listens to <see cref="SystemEvents"/>, which runs its own hidden window when the caller has no message loop.</summary>
[SupportedOSPlatform("windows")]
public sealed class WindowsSystemEventSource : ISystemEventSource
{
    private bool _started;

    public event EventHandler<SystemEventKind>? Occurred;

    public void Start()
    {
        if (_started)
        {
            return;
        }

        _started = true;
        SystemEvents.SessionSwitch += OnSessionSwitch;
        SystemEvents.DisplaySettingsChanged += OnDisplaySettingsChanged;
        SystemEvents.PowerModeChanged += OnPowerModeChanged;
    }

    public void Dispose()
    {
        if (!_started)
        {
            return;
        }

        _started = false;
        SystemEvents.SessionSwitch -= OnSessionSwitch;
        SystemEvents.DisplaySettingsChanged -= OnDisplaySettingsChanged;
        SystemEvents.PowerModeChanged -= OnPowerModeChanged;
    }

    private void OnSessionSwitch(object sender, SessionSwitchEventArgs e)
    {
        switch (e.Reason)
        {
            case SessionSwitchReason.SessionLogon:
                Occurred?.Invoke(this, SystemEventKind.Logon);
                break;
            case SessionSwitchReason.SessionUnlock:
                Occurred?.Invoke(this, SystemEventKind.Unlock);
                break;
        }
    }

    private void OnDisplaySettingsChanged(object? sender, EventArgs e) => Occurred?.Invoke(this, SystemEventKind.DisplayChange);

    private void OnPowerModeChanged(object sender, PowerModeChangedEventArgs e)
    {
        if (e.Mode == PowerModes.Resume)
        {
            Occurred?.Invoke(this, SystemEventKind.Resume);
        }
    }
}
