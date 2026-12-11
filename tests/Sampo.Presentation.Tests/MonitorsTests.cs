using Sampo.Core.Display;
using Sampo.Core.Images;
using Sampo.Presentation.ViewModels;
using static Sampo.Presentation.Tests.Harness;

namespace Sampo.Presentation.Tests;

public class MonitorsTests
{
    [Fact]
    public async Task Lists_monitors_with_name_size_and_picture()
    {
        using var h = new Harness();
        h.Backend.Shown["m0"] = P("x.jpg");
        await h.StartAsync();

        var m = h.Main.Monitors.Monitors;
        Assert.Equal(2, m.Count);
        Assert.Equal(h.Main.Text.Format(h.Main.Text.MonitorName, 1), m[0].Name);
        Assert.Equal(h.Main.Text.Format(h.Main.Text.MonitorDetails, 1920, 1080, h.Main.Text.Landscape), m[0].Details);
        Assert.Equal(P("x.jpg"), m[0].CurrentImage);
        Assert.True(m[0].Rotate);
        Assert.True(m[0].UseAllFolders);
    }

    [Fact]
    public async Task The_map_keeps_proportions_and_fits_the_canvas()
    {
        using var h = new Harness(monitors: 0);
        h.Backend.Monitors.Add(new MonitorInfo("a", 0, new ScreenRect(0, 0, 2560, 1440)));
        h.Backend.Monitors.Add(new MonitorInfo("b", 1, new ScreenRect(2560, -400, 3640, 1520)));
        await h.StartAsync();

        var m = h.Main.Monitors.Monitors;
        foreach (var x in m)
        {
            Assert.InRange(x.MapLeft, 0, MonitorsViewModel.MapWidth);
            Assert.InRange(x.MapTop, 0, MonitorsViewModel.MapHeight);
            Assert.InRange(x.MapLeft + x.MapWidth, 0, MonitorsViewModel.MapWidth);
            Assert.InRange(x.MapTop + x.MapHeight, 0, MonitorsViewModel.MapHeight);
        }

        Assert.True(m[1].MapHeight > m[1].MapWidth, "the portrait monitor stays portrait");
        Assert.True(m[0].MapLeft < m[1].MapLeft);
        Assert.True(m[1].MapTop < m[0].MapTop, "the second monitor sits higher");
    }

    [Fact]
    public async Task Turning_rotation_off_for_a_monitor_is_saved_and_applied()
    {
        using var h = new Harness();
        h.AddFolderOnDisk("pics", 6);
        await h.StartAsync(l => l.AddSource(new ImageSource(P("pics"))));
        h.Backend.Shown["m1"] = P("kept.jpg");

        h.Main.Monitors.Monitors[1].Rotate = false;
        h.Main.NextCommand.Execute(null);

        Assert.False(h.ReadSettingsFile().MonitorFor("m1")!.Rotate);
        Assert.Equal(P("kept.jpg"), h.Backend.Shown["m1"]);

        h.Main.Monitors.Monitors[1].Rotate = true;
        Assert.Empty(h.ReadSettingsFile().Monitors);
    }

    [Fact]
    public async Task Chosen_folders_restrict_a_monitor()
    {
        using var h = new Harness();
        h.AddFolderOnDisk("wide", 6);
        h.AddFolderOnDisk("tall", 6);
        await h.StartAsync(l =>
        {
            l.AddSource(new ImageSource(P("wide")));
            l.AddSource(new ImageSource(P("tall")));
        });
        var monitor = h.Main.Monitors.Monitors[1];

        monitor.UseChosenFolders = true;
        Assert.Empty(h.ReadSettingsFile().Monitors);
        monitor.Folders.Single(f => f.Name == "tall").IsChecked = true;

        Assert.Equal(new[] { P("tall") }, h.ReadSettingsFile().MonitorFor("m1")!.Folders);
        for (var i = 0; i < 10; i++)
        {
            h.Main.NextCommand.Execute(null);
            Assert.StartsWith(P("tall"), h.Backend.Shown["m1"], StringComparison.OrdinalIgnoreCase);
        }

        monitor.UseAllFolders = true;
        Assert.Empty(h.ReadSettingsFile().Monitors);
    }

    [Fact]
    public async Task The_folder_hint_shows_only_when_monitors_share_an_image()
    {
        using var h = new Harness();
        await h.StartAsync();
        Assert.True(h.Main.Monitors.FoldersApply);
        Assert.False(h.Main.Monitors.ShowFoldersHint);

        h.Main.Rotation.DisplayModeIndex = 2;

        Assert.False(h.Main.Monitors.FoldersApply);
        Assert.True(h.Main.Monitors.ShowFoldersHint);
    }

    [Fact]
    public async Task Next_on_one_monitor_changes_only_that_one()
    {
        using var h = new Harness();
        h.AddFolderOnDisk("pics", 6);
        await h.StartAsync(l => l.AddSource(new ImageSource(P("pics"))));
        h.Backend.Shown["m0"] = P("pics", "pics00.jpg");

        h.Main.Monitors.Monitors[1].NextCommand.Execute(null);

        Assert.Equal(P("pics", "pics00.jpg"), h.Backend.Shown["m0"]);
        Assert.Equal(h.Backend.Shown["m1"], h.Main.Monitors.Monitors[1].CurrentImage);
    }
}
