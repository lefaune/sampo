using Sampo.Core.Images;
using Sampo.Core.Settings;
using static Sampo.Presentation.Tests.Harness;

namespace Sampo.Presentation.Tests;

public class ControllerTests
{
    [Fact]
    public async Task Start_loads_files_scans_and_starts_the_timer()
    {
        using var h = new Harness();
        h.AddFolderOnDisk("pics", 5);
        h.SaveSettings(s => s.Rotation.Interval = TimeSpan.FromMinutes(5));

        await h.StartAsync(l => l.AddSource(new ImageSource(P("pics"))));

        Assert.Equal(5, h.Controller.Library.AllImages.Count);
        Assert.True(h.Controller.HasScanned);
        Assert.False(h.Controller.IsScanning);
        Assert.Equal(h.Time.GetUtcNow() + TimeSpan.FromMinutes(5), h.Controller.Scheduler.NextChangeAt);
    }

    [Fact]
    public async Task The_timer_changes_the_wallpaper_and_saves_the_history()
    {
        using var h = new Harness();
        h.AddFolderOnDisk("pics", 5);
        h.SaveSettings(s =>
        {
            s.Rotation.Interval = TimeSpan.FromMinutes(5);
            s.Triggers.OnLogon = false;
        });
        await h.StartAsync(l => l.AddSource(new ImageSource(P("pics"))));
        var changes = 0;
        h.Controller.WallpaperChanged += (_, _) => changes++;

        h.Time.Advance(TimeSpan.FromMinutes(5));

        Assert.Equal(1, changes);
        Assert.Equal(2, h.Backend.Shown.Count);
        Assert.Contains("history", File.ReadAllText(h.LibraryPath));
    }

    [Fact]
    public async Task Logon_change_waits_for_the_first_scan()
    {
        using var h = new Harness();
        h.AddFolderOnDisk("pics", 5);
        await h.StartAsync(l => l.AddSource(new ImageSource(P("pics"))));

        h.Time.Advance(TimeSpan.FromSeconds(3));

        Assert.Equal(2, h.Backend.Shown.Count);
        Assert.Null(h.Main.ProblemMessage);
    }

    [Fact]
    public async Task No_image_is_reported_as_a_problem()
    {
        using var h = new Harness();
        await h.StartAsync();

        h.Main.NextCommand.Execute(null);

        Assert.Equal(h.Main.Text.ProblemNoImages, h.Main.ProblemMessage);
        Assert.True(h.Main.HasProblem);
        h.Main.DismissProblemCommand.Execute(null);
        Assert.False(h.Main.HasProblem);
    }

    [Fact]
    public async Task A_refused_change_is_reported_and_the_app_keeps_going()
    {
        using var h = new Harness();
        h.AddFolderOnDisk("pics", 5);
        await h.StartAsync(l => l.AddSource(new ImageSource(P("pics"))));
        h.Backend.Fail = true;

        h.Main.NextCommand.Execute(null);

        Assert.Contains("refused", h.Main.ProblemMessage);
        h.Backend.Fail = false;
        h.Main.NextCommand.Execute(null);
        Assert.Equal(2, h.Backend.Shown.Count);
        Assert.Null(h.Main.ProblemMessage);
        Assert.Null(h.Controller.LastProblem);
    }

    [Fact]
    public async Task Showing_a_file_Windows_cannot_draw_is_refused_with_a_message_instead_of_a_black_desktop()
    {
        using var h = new Harness();
        h.IsUsable = ImageFile.IsUsableWallpaper;
        await h.StartAsync();
        var heic = Path.Combine(Path.GetDirectoryName(h.SettingsPath)!, "phone.jpg");
        File.WriteAllBytes(heic, new byte[] { 0, 0, 0, 24, (byte)'f', (byte)'t', (byte)'y', (byte)'p', (byte)'h', (byte)'e', (byte)'i', (byte)'c', 0, 0, 0, 0 });

        h.Controller.Show(heic);

        Assert.Empty(h.Backend.Shown);
        Assert.Equal(h.Main.Text.Format(h.Main.Text.ProblemImageUnusable, heic), h.Main.ProblemMessage);
    }

    [Fact]
    public async Task A_broken_settings_file_gives_defaults_and_a_message()
    {
        using var h = new Harness();
        File.WriteAllText(h.SettingsPath, "{ not json");

        await h.StartAsync();

        Assert.Equal(RotationMode.Interval, h.Controller.Settings.Rotation.Mode);
        Assert.NotNull(h.Main.ProblemMessage);
    }

    [Fact]
    public async Task A_load_problem_is_not_cleared_when_a_wallpaper_change_succeeds()
    {
        using var h = new Harness();
        h.AddFolderOnDisk("pics", 5);
        File.WriteAllText(h.SettingsPath, "{ not json");

        await h.StartAsync(l => l.AddSource(new ImageSource(P("pics"))));
        Assert.Equal(ProblemKind.LoadFailed, h.Controller.LastProblem?.Kind);
        Assert.NotNull(h.Main.ProblemMessage);

        h.Main.NextCommand.Execute(null);

        Assert.Equal(2, h.Backend.Shown.Count);
        Assert.Equal(ProblemKind.LoadFailed, h.Controller.LastProblem?.Kind);
        Assert.NotNull(h.Main.ProblemMessage);
    }

    [Fact]
    public async Task Removing_a_source_drops_it_from_the_monitors()
    {
        using var h = new Harness();
        h.AddFolderOnDisk("a", 3);
        h.AddFolderOnDisk("b", 3);
        h.SaveSettings(s => s.Monitors.Add(new MonitorSettings { Id = "m0", Folders = { P("a"), P("b") } }));
        await h.StartAsync(l =>
        {
            l.AddSource(new ImageSource(P("a")));
            l.AddSource(new ImageSource(P("b")));
        });

        await h.Controller.RemoveSourceAsync(P("a"));

        Assert.Equal(new[] { P("b") }, h.ReadSettingsFile().MonitorFor("m0")!.Folders);
        Assert.Equal(3, h.Controller.Library.AllImages.Count);
    }

    [Fact]
    public async Task Pausing_saves_and_stops_the_timer()
    {
        using var h = new Harness();
        await h.StartAsync();

        h.Main.TogglePauseCommand.Execute(null);

        Assert.True(h.ReadSettingsFile().Rotation.Paused);
        Assert.Null(h.Controller.Scheduler.NextChangeAt);
        Assert.Equal(h.Main.Text.StatusPaused, h.Main.StatusText);
        Assert.Equal(h.Main.Text.TrayResume, h.Main.PauseMenuLabel);

        h.Main.TogglePauseCommand.Execute(null);
        Assert.False(h.Main.IsPaused);
        Assert.Equal(h.Main.Text.TrayPause, h.Main.PauseMenuLabel);
    }

    [Fact]
    public async Task A_display_change_rebuilds_the_monitor_list()
    {
        using var h = new Harness(monitors: 2);
        await h.StartAsync();
        Assert.Equal(2, h.Main.Monitors.Monitors.Count);

        h.Backend.Monitors.RemoveAt(1);
        h.Events.Raise(Sampo.Core.Scheduling.SystemEventKind.DisplayChange);

        Assert.Single(h.Main.Monitors.Monitors);
    }
}
