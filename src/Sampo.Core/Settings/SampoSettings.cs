using Sampo.Core.Display;
using Sampo.Core.Engine;

namespace Sampo.Core.Settings;

/// <summary>When the wallpaper changes on its own.</summary>
public enum RotationMode
{
    /// <summary>Every <see cref="RotationSettings.Interval"/>.</summary>
    Interval,

    /// <summary>After a random delay between <see cref="RotationSettings.RandomMin"/> and <see cref="RotationSettings.RandomMax"/>.</summary>
    Random,

    /// <summary>No timer: only on request (hotkey, tray, CLI) and on the enabled events.</summary>
    OnDemand,
}

public sealed class RotationSettings
{
    public RotationMode Mode { get; set; } = RotationMode.Interval;

    public TimeSpan Interval { get; set; } = TimeSpan.FromMinutes(30);

    public TimeSpan RandomMin { get; set; } = TimeSpan.FromMinutes(10);

    public TimeSpan RandomMax { get; set; } = TimeSpan.FromMinutes(60);

    /// <summary>Stops the timer and the events until resumed. A request on demand still works.</summary>
    public bool Paused { get; set; }

    /// <summary>A change made by hand or by an event starts the timer again from zero.</summary>
    public bool RestartTimerAfterChange { get; set; } = true;
}

/// <summary>Things that happen on the computer and can change the wallpaper.</summary>
public sealed class EventTriggerSettings
{
    /// <summary>When Sampo starts with the session, and when a user logs on to it.</summary>
    public bool OnLogon { get; set; } = true;

    /// <summary>When the session is unlocked.</summary>
    public bool OnUnlock { get; set; }

    /// <summary>When a monitor is plugged, unplugged, or its resolution changes.</summary>
    public bool OnDisplayChange { get; set; } = true;

    /// <summary>When the computer wakes from sleep.</summary>
    public bool OnResume { get; set; }

    /// <summary>Times of day, in local time, at which the wallpaper changes.</summary>
    public List<TimeOnly> TimesOfDay { get; set; } = new();
}

public sealed class DisplaySettings
{
    public MultiMonitorMode Mode { get; set; } = MultiMonitorMode.DifferentPerMonitor;

    public WallpaperFit Fit { get; set; } = WallpaperFit.Fill;
}

/// <summary>Everything the user sets, saved in settings.json.</summary>
public sealed class SampoSettings
{
    public const int CurrentVersion = 1;

    public static readonly TimeSpan MinimumDelay = TimeSpan.FromSeconds(10);

    public static readonly TimeSpan MaximumDelay = TimeSpan.FromDays(7);

    public int Version { get; set; } = CurrentVersion;

    public RotationSettings Rotation { get; set; } = new();

    public EventTriggerSettings Triggers { get; set; } = new();

    public DisplaySettings Display { get; set; } = new();

    /// <summary>Puts every value back in range, so a file edited by hand cannot stop the app.</summary>
    public SampoSettings Normalize()
    {
        Rotation ??= new RotationSettings();
        Triggers ??= new EventTriggerSettings();
        Display ??= new DisplaySettings();
        Version = CurrentVersion;

        if (!Enum.IsDefined(Rotation.Mode))
        {
            Rotation.Mode = RotationMode.Interval;
        }

        Rotation.Interval = Clamp(Rotation.Interval);
        Rotation.RandomMin = Clamp(Rotation.RandomMin);
        Rotation.RandomMax = Clamp(Rotation.RandomMax);
        if (Rotation.RandomMax < Rotation.RandomMin)
        {
            (Rotation.RandomMin, Rotation.RandomMax) = (Rotation.RandomMax, Rotation.RandomMin);
        }

        Triggers.TimesOfDay = (Triggers.TimesOfDay ?? new List<TimeOnly>())
            .Select(t => new TimeOnly(t.Hour, t.Minute))
            .Distinct()
            .Order()
            .ToList();

        if (!Enum.IsDefined(Display.Mode))
        {
            Display.Mode = MultiMonitorMode.DifferentPerMonitor;
        }

        if (!Enum.IsDefined(Display.Fit))
        {
            Display.Fit = WallpaperFit.Fill;
        }

        return this;
    }

    public EngineOptions ToEngineOptions() => new() { Mode = Display.Mode, Fit = Display.Fit };

    private static TimeSpan Clamp(TimeSpan value) =>
        value < MinimumDelay ? MinimumDelay : value > MaximumDelay ? MaximumDelay : value;
}
