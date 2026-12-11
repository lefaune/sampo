using Sampo.Core.Settings;

namespace Sampo.Core.Scheduling;

public sealed class RotatedEventArgs : EventArgs
{
    public RotatedEventArgs(RotationReason reason, DateTimeOffset at)
    {
        Reason = reason;
        At = at;
    }

    public RotationReason Reason { get; }

    public DateTimeOffset At { get; }
}

public sealed class RotationFailedEventArgs : EventArgs
{
    public RotationFailedEventArgs(RotationReason reason, Exception error)
    {
        Reason = reason;
        Error = error;
    }

    public RotationReason Reason { get; }

    public Exception Error { get; }
}

/// <summary>
/// Decides when the wallpaper changes: fixed interval, random delay, on demand, times of day and system events.
/// It calls a rotate action and does not know about the engine, so it can be tested with a fake clock.
/// </summary>
/// <remarks>
/// One timer is armed for the nearest deadline, and never for more than <see cref="MaxTimerWait"/>: deadlines are
/// wall-clock times, checked again at least that often, so a change due while the computer slept still happens on wake.
/// </remarks>
public sealed class RotationScheduler : IDisposable
{
    /// <summary>The longest the timer sleeps before it looks at the clock again.</summary>
    public static readonly TimeSpan MaxTimerWait = TimeSpan.FromMinutes(1);

    private static readonly TimeSpan Tolerance = TimeSpan.FromMilliseconds(50);

    private readonly object _gate = new();
    private readonly object _rotateGate = new();
    private readonly Action<RotationReason> _rotate;
    private readonly TimeProvider _time;
    private readonly Random _random;
    private readonly ISystemEventSource? _events;

    private SampoSettings _settings;
    private ITimer? _timer;
    private bool _started;
    private bool _disposed;
    private DateTimeOffset? _timerDue;
    private DateTimeOffset? _timeOfDayDue;
    private (RotationReason Reason, DateTimeOffset Due)? _pendingEvent;

    public RotationScheduler(
        Action<RotationReason> rotate,
        SampoSettings settings,
        TimeProvider? time = null,
        ISystemEventSource? events = null,
        Random? random = null)
    {
        _rotate = rotate;
        _settings = settings.Normalize();
        _time = time ?? TimeProvider.System;
        _events = events;
        _random = random ?? Random.Shared;
    }

    /// <summary>After a change. Raised on the thread that made the change.</summary>
    public event EventHandler<RotatedEventArgs>? Rotated;

    /// <summary>When the rotate action throws. The scheduler keeps going.</summary>
    public event EventHandler<RotationFailedEventArgs>? RotationFailed;

    /// <summary>When <see cref="NextChangeAt"/> may have changed.</summary>
    public event EventHandler? ScheduleChanged;

    /// <summary>
    /// How long to wait after an event before changing, so that bursts (a monitor plugged in sends several, an unlock
    /// often follows a resume) give one change, and the monitor layout has settled.
    /// </summary>
    public TimeSpan EventDelay { get; set; } = TimeSpan.FromSeconds(3);

    public SampoSettings Settings
    {
        get
        {
            lock (_gate)
            {
                return _settings;
            }
        }
    }

    public bool IsPaused => Settings.Rotation.Paused;

    /// <summary>The next planned change by the timer or a time of day; null when none is planned.</summary>
    public DateTimeOffset? NextChangeAt
    {
        get
        {
            lock (_gate)
            {
                return Earliest(_timerDue, _timeOfDayDue);
            }
        }
    }

    public void Start()
    {
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            if (_started)
            {
                return;
            }

            _started = true;
            _timer = _time.CreateTimer(_ => OnTimer(), null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
            var now = _time.GetUtcNow();
            PlanTimer(now);
            PlanTimeOfDay(now);

            // Sampo is started with the session, so its start is the logon.
            if (_settings.Triggers.OnLogon && !_settings.Rotation.Paused)
            {
                _pendingEvent = (RotationReason.Logon, now + EventDelay);
            }

            Arm(now);
        }

        if (_events is not null)
        {
            _events.Occurred += OnSystemEvent;
            _events.Start();
        }

        ScheduleChanged?.Invoke(this, EventArgs.Empty);
    }

    public void Stop()
    {
        lock (_gate)
        {
            if (!_started)
            {
                return;
            }

            _started = false;
            _timer?.Dispose();
            _timer = null;
            _timerDue = null;
            _timeOfDayDue = null;
            _pendingEvent = null;
        }

        if (_events is not null)
        {
            _events.Occurred -= OnSystemEvent;
        }

        ScheduleChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Changes the wallpaper now, on the calling thread. Works while paused.</summary>
    public void RotateNow() => Execute(RotationReason.OnDemand);

    /// <summary>Takes new settings (from the window or the file) and plans again from now.</summary>
    public void UpdateSettings(SampoSettings settings)
    {
        lock (_gate)
        {
            _settings = settings.Normalize();
            if (!_started)
            {
                return;
            }

            var now = _time.GetUtcNow();
            PlanTimer(now);
            PlanTimeOfDay(now);
            if (_settings.Rotation.Paused)
            {
                _pendingEvent = null;
            }

            Arm(now);
        }

        ScheduleChanged?.Invoke(this, EventArgs.Empty);
    }

    public void Pause() => SetPaused(true);

    public void Resume() => SetPaused(false);

    /// <summary>Reports an event as if the system had sent it.</summary>
    public void Notify(SystemEventKind kind) => OnSystemEvent(this, kind);

    public void Dispose()
    {
        Stop();
        lock (_gate)
        {
            _disposed = true;
        }
    }

    internal static DateTimeOffset? NextTimeOfDay(IEnumerable<TimeOnly> times, DateTimeOffset after, TimeZoneInfo zone)
    {
        var localToday = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(after, zone).DateTime);
        DateTimeOffset? best = null;
        foreach (var time in times)
        {
            for (var day = 0; day <= 2; day++)
            {
                var local = localToday.AddDays(day).ToDateTime(time);
                if (zone.IsInvalidTime(local))
                {
                    // Skipped by a clock change in spring: use the first minute after the jump.
                    local = local.AddHours(1);
                }

                var offset = zone.IsAmbiguousTime(local) ? zone.GetAmbiguousTimeOffsets(local).Max() : zone.GetUtcOffset(local);
                var candidate = new DateTimeOffset(local, offset);
                if (candidate > after)
                {
                    if (best is null || candidate < best)
                    {
                        best = candidate;
                    }

                    break;
                }
            }
        }

        return best;
    }

    private void SetPaused(bool paused)
    {
        SampoSettings settings;
        lock (_gate)
        {
            if (_settings.Rotation.Paused == paused)
            {
                return;
            }

            _settings.Rotation.Paused = paused;
            settings = _settings;
        }

        UpdateSettings(settings);
    }

    private void OnSystemEvent(object? sender, SystemEventKind kind)
    {
        lock (_gate)
        {
            if (!_started || _settings.Rotation.Paused)
            {
                return;
            }

            var now = _time.GetUtcNow();
            if (kind == SystemEventKind.Resume)
            {
                // The clock may have moved a lot; plan the times of day again.
                PlanTimeOfDay(now);
            }

            var triggers = _settings.Triggers;
            var enabled = kind switch
            {
                SystemEventKind.Logon => triggers.OnLogon,
                SystemEventKind.Unlock => triggers.OnUnlock,
                SystemEventKind.DisplayChange => triggers.OnDisplayChange,
                SystemEventKind.Resume => triggers.OnResume,
                _ => false,
            };

            if (enabled)
            {
                // Each event pushes the change back, so a burst gives one change once things are quiet.
                var reason = _pendingEvent?.Reason ?? ToReason(kind);
                _pendingEvent = (reason, now + EventDelay);
            }

            Arm(now);
        }
    }

    private void OnTimer()
    {
        RotationReason? reason = null;
        lock (_gate)
        {
            if (!_started)
            {
                return;
            }

            var now = _time.GetUtcNow();
            var limit = now + Tolerance;
            if (_pendingEvent is { } pending && pending.Due <= limit)
            {
                reason = pending.Reason;
                _pendingEvent = null;
            }

            if (_timeOfDayDue is { } tod && tod <= limit)
            {
                reason ??= RotationReason.TimeOfDay;
                PlanTimeOfDay(now);
            }

            if (_timerDue is { } due && due <= limit)
            {
                reason ??= RotationReason.Timer;
                PlanTimer(now);
            }

            if (reason is null)
            {
                Arm(now);
            }
        }

        if (reason is { } r)
        {
            Execute(r);
        }
    }

    private void Execute(RotationReason reason)
    {
        var ok = false;
        lock (_rotateGate)
        {
            try
            {
                _rotate(reason);
                ok = true;
            }
            catch (Exception ex)
            {
                RotationFailed?.Invoke(this, new RotationFailedEventArgs(reason, ex));
            }
        }

        lock (_gate)
        {
            if (_started)
            {
                var now = _time.GetUtcNow();
                if (reason != RotationReason.Timer && _settings.Rotation.RestartTimerAfterChange)
                {
                    PlanTimer(now);
                }

                Arm(now);
            }
        }

        if (ok)
        {
            Rotated?.Invoke(this, new RotatedEventArgs(reason, _time.GetUtcNow()));
        }

        ScheduleChanged?.Invoke(this, EventArgs.Empty);
    }

    // The methods below are called with _gate held.
    private void PlanTimer(DateTimeOffset now)
    {
        var rotation = _settings.Rotation;
        _timerDue = rotation.Paused ? null : rotation.Mode switch
        {
            RotationMode.Interval => now + rotation.Interval,
            RotationMode.Random => now + RandomDelay(rotation.RandomMin, rotation.RandomMax),
            _ => null,
        };
    }

    private void PlanTimeOfDay(DateTimeOffset now) =>
        _timeOfDayDue = _settings.Rotation.Paused ? null : NextTimeOfDay(_settings.Triggers.TimesOfDay, now, _time.LocalTimeZone);

    private void Arm(DateTimeOffset now)
    {
        if (_timer is null)
        {
            return;
        }

        var next = Earliest(Earliest(_timerDue, _timeOfDayDue), _pendingEvent?.Due);
        if (next is null)
        {
            _timer.Change(Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
            return;
        }

        var wait = next.Value - now;
        wait = wait < TimeSpan.Zero ? TimeSpan.Zero : wait > MaxTimerWait ? MaxTimerWait : wait;
        _timer.Change(wait, Timeout.InfiniteTimeSpan);
    }

    private TimeSpan RandomDelay(TimeSpan min, TimeSpan max) =>
        min + TimeSpan.FromTicks((long)((max - min).Ticks * _random.NextDouble()));

    private static DateTimeOffset? Earliest(DateTimeOffset? a, DateTimeOffset? b) =>
        a is null ? b : b is null ? a : a < b ? a : b;

    private static RotationReason ToReason(SystemEventKind kind) => kind switch
    {
        SystemEventKind.Logon => RotationReason.Logon,
        SystemEventKind.Unlock => RotationReason.Unlock,
        SystemEventKind.DisplayChange => RotationReason.DisplayChange,
        _ => RotationReason.Resume,
    };
}
