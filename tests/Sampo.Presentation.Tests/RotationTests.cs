using Sampo.Core.Display;
using Sampo.Core.Engine;
using Sampo.Core.Settings;
using Sampo.Presentation.ViewModels;

namespace Sampo.Presentation.Tests;

public class RotationTests
{
    [Theory]
    [InlineData(90, 90, 1)]
    [InlineData(120, 2, 2)]
    [InlineData(1440, 1, 3)]
    [InlineData(0.5, 30, 0)]
    public void Durations_show_in_the_largest_exact_unit(double minutes, double amount, int unit)
    {
        var editor = new DurationEditor(_ => { });

        editor.Load(TimeSpan.FromMinutes(minutes));

        Assert.Equal(amount, editor.Amount);
        Assert.Equal(unit, editor.UnitIndex);
    }

    [Fact]
    public void Editing_reports_the_new_value_but_loading_does_not()
    {
        var values = new List<TimeSpan>();
        var editor = new DurationEditor(values.Add);
        editor.Load(TimeSpan.FromMinutes(30));
        Assert.Empty(values);

        editor.Amount = 45;
        editor.UnitIndex = 2;
        editor.Amount = double.NaN;
        editor.UnitIndex = -1;

        Assert.Equal(new[] { TimeSpan.FromMinutes(45), TimeSpan.FromHours(45) }, values);
        Assert.Equal(45, editor.Amount);
    }

    [Fact]
    public async Task Shows_the_saved_settings()
    {
        using var h = new Harness();
        h.SaveSettings(s =>
        {
            s.Rotation.Mode = RotationMode.Random;
            s.Rotation.RandomMin = TimeSpan.FromMinutes(5);
            s.Rotation.RandomMax = TimeSpan.FromHours(2);
            s.Triggers.OnUnlock = true;
            s.Triggers.TimesOfDay = new() { new TimeOnly(7, 30) };
            s.Display.Fit = WallpaperFit.Center;
        });
        await h.StartAsync();
        var r = h.Main.Rotation;

        Assert.True(r.IsRandom);
        Assert.False(r.IsInterval);
        Assert.Equal((5, 1), (r.RandomMin.Amount, r.RandomMin.UnitIndex));
        Assert.Equal((2, 2), (r.RandomMax.Amount, r.RandomMax.UnitIndex));
        Assert.True(r.OnUnlock);
        Assert.Equal(new TimeOnly(7, 30), Assert.Single(r.TimesOfDay).Time);
        Assert.Equal(3, r.FitIndex);
    }

    [Fact]
    public async Task Changes_are_saved_and_rescheduled()
    {
        using var h = new Harness();
        await h.StartAsync();
        var r = h.Main.Rotation;

        r.Interval.Amount = 2;
        r.Interval.UnitIndex = 2;

        Assert.Equal(TimeSpan.FromHours(2), h.ReadSettingsFile().Rotation.Interval);
        Assert.Equal(h.Time.GetUtcNow() + TimeSpan.FromHours(2), h.Controller.Scheduler.NextChangeAt);

        r.IsOnDemand = true;
        r.IsInterval = false;
        Assert.Equal(RotationMode.OnDemand, h.ReadSettingsFile().Rotation.Mode);
        Assert.Null(h.Controller.Scheduler.NextChangeAt);
        Assert.Equal(h.Main.Text.StatusOnDemand, h.Main.StatusText);
    }

    [Fact]
    public async Task A_minimum_above_the_maximum_pushes_the_maximum_up()
    {
        using var h = new Harness();
        await h.StartAsync();
        var r = h.Main.Rotation;

        r.RandomMin.Load(TimeSpan.FromMinutes(10));
        r.RandomMin.UnitIndex = 2;

        var saved = h.ReadSettingsFile().Rotation;
        Assert.Equal(TimeSpan.FromHours(10), saved.RandomMin);
        Assert.Equal(TimeSpan.FromHours(10), saved.RandomMax);
        Assert.Equal((10, 2), (r.RandomMax.Amount, r.RandomMax.UnitIndex));
    }

    [Fact]
    public async Task Too_short_an_interval_is_put_back_in_range()
    {
        using var h = new Harness();
        await h.StartAsync();

        h.Main.Rotation.Interval.UnitIndex = 0;
        h.Main.Rotation.Interval.Amount = 2;

        Assert.Equal(SampoSettings.MinimumDelay, h.Controller.Settings.Rotation.Interval);
        Assert.Equal(10, h.Main.Rotation.Interval.Amount);
    }

    [Fact]
    public async Task Times_of_day_are_added_once_and_removed()
    {
        using var h = new Harness();
        await h.StartAsync();
        var r = h.Main.Rotation;
        Assert.True(r.HasNoTimesOfDay);

        r.NewTime = new TimeSpan(19, 45, 12);
        r.AddTimeCommand.Execute(null);
        r.AddTimeCommand.Execute(null);

        var item = Assert.Single(r.TimesOfDay);
        Assert.Equal(new TimeOnly(19, 45), item.Time);
        Assert.Equal(new[] { new TimeOnly(19, 45) }, h.ReadSettingsFile().Triggers.TimesOfDay);

        item.RemoveCommand.Execute(null);
        Assert.Empty(r.TimesOfDay);
    }

    [Fact]
    public async Task Triggers_display_and_fit()
    {
        using var h = new Harness();
        await h.StartAsync();
        var r = h.Main.Rotation;

        r.OnResume = true;
        r.OnLogon = false;
        r.RestartTimerAfterChange = false;
        r.DisplayModeIndex = 1;
        r.FitIndex = 1;
        r.FitIndex = 99;

        var s = h.ReadSettingsFile();
        Assert.True(s.Triggers.OnResume);
        Assert.False(s.Triggers.OnLogon);
        Assert.False(s.Rotation.RestartTimerAfterChange);
        Assert.Equal(MultiMonitorMode.SameOnAll, s.Display.Mode);
        Assert.Equal(WallpaperFit.Fit, s.Display.Fit);
        Assert.True(r.FitApplies);

        r.DisplayModeIndex = 2;
        Assert.False(r.FitApplies);
    }

    [Fact]
    public async Task Status_gives_the_time_of_the_next_change()
    {
        using var h = new Harness();
        h.Time.SetLocalTimeZone(TimeZoneInfo.Utc);
        h.SaveSettings(s => s.Rotation.Interval = TimeSpan.FromMinutes(30));
        h.SaveSettings(s =>
        {
            s.Rotation.Interval = TimeSpan.FromMinutes(30);
            s.Ui.Language = "fr";
        });
        await h.StartAsync();

        Assert.Equal("Prochain changement à 09:30", h.Main.StatusText);
        Assert.Equal("Sampo · Prochain changement à 09:30", h.Main.TrayToolTip);

        h.Main.Rotation.Interval.Load(TimeSpan.FromDays(1));
        h.Main.Rotation.Interval.Amount = 2;
        Assert.StartsWith("Prochain changement le ", h.Main.StatusText);
    }
}
