using Microsoft.Extensions.Time.Testing;
using Sampo.Core.Scheduling;
using Sampo.Core.Settings;

namespace Sampo.Core.Tests;

public class RotationSchedulerTests
{
    private static readonly DateTimeOffset Start = new(2026, 12, 11, 8, 0, 0, TimeSpan.Zero);

    private sealed class FakeEvents : ISystemEventSource
    {
        public event EventHandler<SystemEventKind>? Occurred;

        public bool Started { get; private set; }

        public void Raise(SystemEventKind kind) => Occurred?.Invoke(this, kind);

        public void Start() => Started = true;

        public void Dispose()
        {
        }
    }

    private sealed class Harness : IDisposable
    {
        public Harness(Action<SampoSettings>? configure = null, Action<RotationReason>? rotate = null)
        {
            Settings = new SampoSettings();
            Settings.Triggers.OnLogon = false;
            configure?.Invoke(Settings);
            Time.SetLocalTimeZone(TimeZoneInfo.Utc);
            Scheduler = new RotationScheduler(
                r =>
                {
                    Reasons.Add(r);
                    rotate?.Invoke(r);
                },
                Settings,
                Time,
                Events,
                new Random(7));
            Scheduler.RotationFailed += (_, e) => Failures.Add(e.Error);
        }

        public FakeTimeProvider Time { get; } = new(Start);

        public FakeEvents Events { get; } = new();

        public SampoSettings Settings { get; }

        public RotationScheduler Scheduler { get; }

        public List<RotationReason> Reasons { get; } = new();

        public List<Exception> Failures { get; } = new();

        public void Advance(TimeSpan total, TimeSpan? step = null)
        {
            var by = step ?? TimeSpan.FromSeconds(1);
            for (var t = TimeSpan.Zero; t < total; t += by)
            {
                Time.Advance(by);
            }
        }

        public void Dispose() => Scheduler.Dispose();
    }

    [Fact]
    public void Interval_mode_changes_every_interval()
    {
        using var h = new Harness(s => s.Rotation.Interval = TimeSpan.FromMinutes(5));
        h.Scheduler.Start();

        Assert.Equal(Start.AddMinutes(5), h.Scheduler.NextChangeAt);
        h.Advance(TimeSpan.FromMinutes(4) + TimeSpan.FromSeconds(59));
        Assert.Empty(h.Reasons);
        h.Advance(TimeSpan.FromSeconds(1));
        Assert.Equal(new[] { RotationReason.Timer }, h.Reasons);

        h.Advance(TimeSpan.FromMinutes(10));
        Assert.Equal(3, h.Reasons.Count);
    }

    [Fact]
    public void Long_interval_still_fires_on_time()
    {
        using var h = new Harness(s => s.Rotation.Interval = TimeSpan.FromHours(3));
        h.Scheduler.Start();
        h.Advance(TimeSpan.FromHours(3) - TimeSpan.FromMinutes(1), TimeSpan.FromMinutes(1));
        Assert.Empty(h.Reasons);
        h.Advance(TimeSpan.FromMinutes(1), TimeSpan.FromMinutes(1));
        Assert.Single(h.Reasons);
    }

    [Fact]
    public void Random_mode_waits_between_min_and_max()
    {
        using var h = new Harness(s =>
        {
            s.Rotation.Mode = RotationMode.Random;
            s.Rotation.RandomMin = TimeSpan.FromMinutes(2);
            s.Rotation.RandomMax = TimeSpan.FromMinutes(6);
        });
        var times = new List<DateTimeOffset>();
        h.Scheduler.Rotated += (_, e) => times.Add(e.At);
        h.Scheduler.Start();

        h.Advance(TimeSpan.FromHours(2), TimeSpan.FromSeconds(10));

        var previous = Start;
        var gaps = new List<TimeSpan>();
        foreach (var t in times)
        {
            gaps.Add(t - previous);
            previous = t;
        }

        Assert.True(gaps.Count >= 20);
        Assert.All(gaps, g => Assert.InRange(g, TimeSpan.FromMinutes(2), TimeSpan.FromMinutes(6) + TimeSpan.FromSeconds(10)));
        Assert.True(gaps.Distinct().Count() > 5, "delays should vary");
    }

    [Fact]
    public void OnDemand_mode_has_no_timer_but_RotateNow_works()
    {
        using var h = new Harness(s => s.Rotation.Mode = RotationMode.OnDemand);
        h.Scheduler.Start();
        Assert.Null(h.Scheduler.NextChangeAt);
        h.Advance(TimeSpan.FromHours(5), TimeSpan.FromMinutes(1));
        Assert.Empty(h.Reasons);

        h.Scheduler.RotateNow();
        Assert.Equal(new[] { RotationReason.OnDemand }, h.Reasons);
    }

    [Fact]
    public void RotateNow_restarts_the_timer()
    {
        using var h = new Harness(s => s.Rotation.Interval = TimeSpan.FromMinutes(10));
        h.Scheduler.Start();
        h.Advance(TimeSpan.FromMinutes(8));
        h.Scheduler.RotateNow();
        Assert.Equal(Start.AddMinutes(18), h.Scheduler.NextChangeAt);
        h.Advance(TimeSpan.FromMinutes(5));
        Assert.Equal(new[] { RotationReason.OnDemand }, h.Reasons);
    }

    [Fact]
    public void RotateNow_keeps_the_timer_when_asked_to()
    {
        using var h = new Harness(s =>
        {
            s.Rotation.Interval = TimeSpan.FromMinutes(10);
            s.Rotation.RestartTimerAfterChange = false;
        });
        h.Scheduler.Start();
        h.Advance(TimeSpan.FromMinutes(8));
        h.Scheduler.RotateNow();
        Assert.Equal(Start.AddMinutes(10), h.Scheduler.NextChangeAt);
    }

    [Fact]
    public void Pause_stops_everything_but_on_demand()
    {
        using var h = new Harness(s =>
        {
            s.Rotation.Interval = TimeSpan.FromMinutes(1);
            s.Triggers.OnUnlock = true;
        });
        h.Scheduler.Start();
        h.Scheduler.Pause();
        Assert.True(h.Scheduler.IsPaused);
        Assert.Null(h.Scheduler.NextChangeAt);

        h.Events.Raise(SystemEventKind.Unlock);
        h.Advance(TimeSpan.FromMinutes(10));
        Assert.Empty(h.Reasons);

        h.Scheduler.RotateNow();
        Assert.Single(h.Reasons);

        h.Scheduler.Resume();
        h.Advance(TimeSpan.FromMinutes(1));
        Assert.Equal(2, h.Reasons.Count);
    }

    [Fact]
    public void Pausing_drops_an_event_waiting_to_fire()
    {
        using var h = new Harness(s => s.Triggers.OnUnlock = true);
        h.Scheduler.Start();
        h.Events.Raise(SystemEventKind.Unlock);
        h.Scheduler.Pause();
        h.Advance(TimeSpan.FromSeconds(10));
        Assert.Empty(h.Reasons);
    }

    [Theory]
    [InlineData(SystemEventKind.Unlock, RotationReason.Unlock)]
    [InlineData(SystemEventKind.DisplayChange, RotationReason.DisplayChange)]
    [InlineData(SystemEventKind.Resume, RotationReason.Resume)]
    [InlineData(SystemEventKind.Logon, RotationReason.Logon)]
    public void Enabled_events_change_the_wallpaper_after_a_short_delay(SystemEventKind kind, RotationReason expected)
    {
        using var h = new Harness(s =>
        {
            s.Rotation.Mode = RotationMode.OnDemand;
            s.Triggers.OnUnlock = s.Triggers.OnDisplayChange = s.Triggers.OnResume = true;
            s.Triggers.OnLogon = kind == SystemEventKind.Logon;
        });
        h.Scheduler.Start();
        h.Advance(TimeSpan.FromSeconds(10));
        h.Reasons.Clear();

        h.Events.Raise(kind);
        Assert.Empty(h.Reasons);
        h.Advance(TimeSpan.FromSeconds(3));
        Assert.Equal(new[] { expected }, h.Reasons);
    }

    [Fact]
    public void Disabled_events_are_ignored()
    {
        using var h = new Harness(s =>
        {
            s.Rotation.Mode = RotationMode.OnDemand;
            s.Triggers.OnUnlock = false;
            s.Triggers.OnDisplayChange = false;
            s.Triggers.OnResume = false;
        });
        h.Scheduler.Start();
        h.Events.Raise(SystemEventKind.Unlock);
        h.Events.Raise(SystemEventKind.DisplayChange);
        h.Events.Raise(SystemEventKind.Resume);
        h.Events.Raise(SystemEventKind.Logon);
        h.Advance(TimeSpan.FromMinutes(1));
        Assert.Empty(h.Reasons);
    }

    [Fact]
    public void A_burst_of_events_gives_one_change()
    {
        using var h = new Harness(s =>
        {
            s.Rotation.Mode = RotationMode.OnDemand;
            s.Triggers.OnDisplayChange = true;
            s.Triggers.OnUnlock = true;
        });
        h.Scheduler.Start();
        for (var i = 0; i < 5; i++)
        {
            h.Events.Raise(SystemEventKind.DisplayChange);
            h.Advance(TimeSpan.FromSeconds(1));
        }

        h.Events.Raise(SystemEventKind.Unlock);
        h.Advance(TimeSpan.FromSeconds(10));
        Assert.Equal(new[] { RotationReason.DisplayChange }, h.Reasons);
    }

    [Fact]
    public void Starting_counts_as_logon_when_enabled()
    {
        using var h = new Harness(s =>
        {
            s.Rotation.Mode = RotationMode.OnDemand;
            s.Triggers.OnLogon = true;
        });
        h.Scheduler.Start();
        Assert.True(h.Events.Started);
        h.Advance(TimeSpan.FromSeconds(5));
        Assert.Equal(new[] { RotationReason.Logon }, h.Reasons);
    }

    [Fact]
    public void Event_change_restarts_the_interval()
    {
        using var h = new Harness(s =>
        {
            s.Rotation.Interval = TimeSpan.FromMinutes(10);
            s.Triggers.OnUnlock = true;
        });
        h.Scheduler.Start();
        h.Advance(TimeSpan.FromMinutes(9));
        h.Events.Raise(SystemEventKind.Unlock);
        h.Advance(TimeSpan.FromSeconds(3));
        Assert.Equal(Start.AddMinutes(19).AddSeconds(3), h.Scheduler.NextChangeAt);
    }

    [Fact]
    public void Times_of_day_change_the_wallpaper()
    {
        using var h = new Harness(s =>
        {
            s.Rotation.Mode = RotationMode.OnDemand;
            s.Triggers.TimesOfDay = new List<TimeOnly> { new(9, 0), new(7, 30) };
        });
        h.Scheduler.Start();
        Assert.Equal(Start.AddHours(1), h.Scheduler.NextChangeAt);

        h.Advance(TimeSpan.FromHours(1), TimeSpan.FromMinutes(1));
        Assert.Equal(new[] { RotationReason.TimeOfDay }, h.Reasons);
        Assert.Equal(new DateTimeOffset(2026, 12, 12, 7, 30, 0, TimeSpan.Zero), h.Scheduler.NextChangeAt);

        h.Advance(TimeSpan.FromHours(24), TimeSpan.FromMinutes(1));
        Assert.Equal(3, h.Reasons.Count);
    }

    [Fact]
    public void Time_of_day_follows_the_local_time_zone()
    {
        using var h = new Harness(s =>
        {
            s.Rotation.Mode = RotationMode.OnDemand;
            s.Triggers.TimesOfDay = new List<TimeOnly> { new(12, 0) };
        });
        h.Time.SetLocalTimeZone(TimeZoneInfo.CreateCustomTimeZone("UTC+1", TimeSpan.FromHours(1), "UTC+1", "UTC+1"));
        h.Scheduler.Start();
        Assert.Equal(new DateTimeOffset(2026, 12, 11, 11, 0, 0, TimeSpan.Zero), h.Scheduler.NextChangeAt);
    }

    [Fact]
    public void A_time_of_day_missed_during_sleep_happens_on_wake()
    {
        using var h = new Harness(s =>
        {
            s.Rotation.Mode = RotationMode.OnDemand;
            s.Triggers.TimesOfDay = new List<TimeOnly> { new(9, 0) };
        });
        h.Scheduler.Start();

        // One big jump, as when the computer sleeps through the deadline.
        h.Time.Advance(TimeSpan.FromHours(3));
        Assert.Equal(new[] { RotationReason.TimeOfDay }, h.Reasons);
        Assert.Equal(new DateTimeOffset(2026, 12, 12, 9, 0, 0, TimeSpan.Zero), h.Scheduler.NextChangeAt);
    }

    [Fact]
    public void Clock_moved_forward_is_noticed_within_a_minute()
    {
        using var h = new Harness(s => s.Rotation.Interval = TimeSpan.FromHours(2));
        h.Scheduler.Start();

        // The wall clock jumps (sleep) while the timer still counts down: it looks again within MaxTimerWait.
        h.Time.SetUtcNow(Start.AddHours(2).AddSeconds(-30));
        Assert.Empty(h.Reasons);
        h.Advance(RotationScheduler.MaxTimerWait);
        Assert.Single(h.Reasons);
    }

    [Fact]
    public void UpdateSettings_plans_again()
    {
        using var h = new Harness(s => s.Rotation.Interval = TimeSpan.FromHours(1));
        h.Scheduler.Start();
        h.Advance(TimeSpan.FromMinutes(2));

        var settings = new SampoSettings();
        settings.Rotation.Interval = TimeSpan.FromMinutes(1);
        h.Scheduler.UpdateSettings(settings);

        Assert.Equal(Start.AddMinutes(3), h.Scheduler.NextChangeAt);
        h.Advance(TimeSpan.FromMinutes(1));
        Assert.Single(h.Reasons);
    }

    [Fact]
    public void A_failing_rotation_is_reported_and_the_schedule_goes_on()
    {
        var calls = 0;
        using var h = new Harness(
            s => s.Rotation.Interval = TimeSpan.FromMinutes(1),
            _ =>
            {
                if (calls++ == 0)
                {
                    throw new IOException("disk gone");
                }
            });
        var rotated = 0;
        h.Scheduler.Rotated += (_, _) => rotated++;
        h.Scheduler.Start();

        h.Advance(TimeSpan.FromMinutes(2));

        Assert.IsType<IOException>(Assert.Single(h.Failures));
        Assert.Equal(2, h.Reasons.Count);
        Assert.Equal(1, rotated);
    }

    [Fact]
    public void Stop_cancels_the_timer_and_the_events()
    {
        using var h = new Harness(s =>
        {
            s.Rotation.Interval = TimeSpan.FromMinutes(1);
            s.Triggers.OnUnlock = true;
        });
        h.Scheduler.Start();
        h.Scheduler.Stop();
        h.Events.Raise(SystemEventKind.Unlock);
        h.Advance(TimeSpan.FromMinutes(5));
        Assert.Empty(h.Reasons);
        Assert.Null(h.Scheduler.NextChangeAt);
    }

    [Fact]
    public void Next_time_of_day_skips_the_spring_gap()
    {
        var paris = TimeZoneInfo.CreateCustomTimeZone(
            "Test/Paris",
            TimeSpan.FromHours(1),
            "Paris",
            "CET",
            "CEST",
            new[]
            {
                TimeZoneInfo.AdjustmentRule.CreateAdjustmentRule(
                    new DateTime(2000, 1, 1),
                    new DateTime(2099, 12, 31),
                    TimeSpan.FromHours(1),
                    TimeZoneInfo.TransitionTime.CreateFloatingDateRule(new DateTime(1, 1, 1, 2, 0, 0), 3, 5, DayOfWeek.Sunday),
                    TimeZoneInfo.TransitionTime.CreateFloatingDateRule(new DateTime(1, 1, 1, 3, 0, 0), 10, 5, DayOfWeek.Sunday)),
            });

        // 29 March 2026: 02:30 does not exist in Paris, 02:00 jumps to 03:00 (01:00 UTC).
        var after = new DateTimeOffset(2026, 3, 28, 23, 0, 0, TimeSpan.Zero);
        var next = RotationScheduler.NextTimeOfDay(new[] { new TimeOnly(2, 30) }, after, paris);
        Assert.Equal(new DateTimeOffset(2026, 3, 29, 1, 30, 0, TimeSpan.Zero), next);
    }
}
