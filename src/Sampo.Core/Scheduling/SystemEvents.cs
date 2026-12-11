namespace Sampo.Core.Scheduling;

/// <summary>Something that happened on the computer.</summary>
public enum SystemEventKind
{
    Logon,
    Unlock,
    DisplayChange,
    Resume,
}

/// <summary>Reports session and display events. Implemented for Windows by <see cref="Windows.WindowsSystemEventSource"/>.</summary>
public interface ISystemEventSource : IDisposable
{
    event EventHandler<SystemEventKind>? Occurred;

    void Start();
}

/// <summary>Why the wallpaper changed.</summary>
public enum RotationReason
{
    /// <summary>The interval or the random delay ran out.</summary>
    Timer,

    /// <summary>One of the chosen times of day was reached.</summary>
    TimeOfDay,

    /// <summary>Asked for by the user (hotkey, tray, command line).</summary>
    OnDemand,

    Logon,
    Unlock,
    DisplayChange,
    Resume,
}
