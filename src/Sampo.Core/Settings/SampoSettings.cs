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

/// <summary>What one monitor shows. Monitors without an entry rotate from every folder.</summary>
public sealed class MonitorSettings
{
    /// <summary>The device path Windows gives the monitor (<see cref="Display.MonitorInfo.Id"/>).</summary>
    public string Id { get; set; } = string.Empty;

    /// <summary>False keeps the image the monitor has now: rotation leaves it alone.</summary>
    public bool Rotate { get; set; } = true;

    /// <summary>Source folders this monitor takes its images from; empty means all of them.</summary>
    public List<string> Folders { get; set; } = new();

    /// <summary>True when the entry says nothing the defaults do not already say.</summary>
    public bool IsDefault => Rotate && Folders.Count == 0;
}

/// <summary>The window and the tray icon.</summary>
public sealed class UiSettings
{
    public static readonly IReadOnlyList<string> Languages = new[] { "fr", "en", "de" };

    /// <summary>"fr", "en" or "de"; empty follows the Windows display language.</summary>
    public string Language { get; set; } = string.Empty;

    public static readonly IReadOnlyList<string> Themes = new[] { "light", "dark" };

    /// <summary>"light" or "dark"; empty follows the Windows app mode.</summary>
    public string Theme { get; set; } = string.Empty;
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

    /// <summary>Per-monitor choices. Only applies when each monitor shows its own image, except <see cref="MonitorSettings.Rotate"/>, which also applies to the same image on all monitors.</summary>
    public List<MonitorSettings> Monitors { get; set; } = new();

    public UiSettings Ui { get; set; } = new();

    /// <summary>The entry for a monitor, or null when it uses the defaults.</summary>
    public MonitorSettings? MonitorFor(string monitorId) =>
        Monitors.FirstOrDefault(m => string.Equals(m.Id, monitorId, StringComparison.Ordinal));

    /// <summary>Puts every value back in range, so a file edited by hand cannot stop the app.</summary>
    public SampoSettings Normalize()
    {
        Rotation ??= new RotationSettings();
        Triggers ??= new EventTriggerSettings();
        Display ??= new DisplaySettings();
        Ui ??= new UiSettings();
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

        Monitors = (Monitors ?? new List<MonitorSettings>())
            .Where(m => m is not null && !string.IsNullOrWhiteSpace(m.Id))
            .GroupBy(m => m.Id, StringComparer.Ordinal)
            .Select(g => g.Last())
            .ToList();
        foreach (var monitor in Monitors)
        {
            monitor.Folders = (monitor.Folders ?? new List<string>())
                .Where(f => !string.IsNullOrWhiteSpace(f))
                .Select(Images.PathComparer.Normalize)
                .Distinct(Images.PathComparer.Instance)
                .ToList();
        }

        Monitors.RemoveAll(m => m.IsDefault);

        Ui.Language = (Ui.Language ?? string.Empty).Trim().ToLowerInvariant();
        if (!UiSettings.Languages.Contains(Ui.Language))
        {
            Ui.Language = string.Empty;
        }

        Ui.Theme = (Ui.Theme ?? string.Empty).Trim().ToLowerInvariant();
        if (!UiSettings.Themes.Contains(Ui.Theme))
        {
            Ui.Theme = string.Empty;
        }

        return this;
    }

    public EngineOptions ToEngineOptions() => new()
    {
        Mode = Display.Mode,
        Fit = Display.Fit,
        Monitors = Monitors.ToDictionary(m => m.Id, m => new MonitorOptions(m.Rotate, m.Folders), StringComparer.Ordinal),
    };

    private static TimeSpan Clamp(TimeSpan value) =>
        value < MinimumDelay ? MinimumDelay : value > MaximumDelay ? MaximumDelay : value;
}
