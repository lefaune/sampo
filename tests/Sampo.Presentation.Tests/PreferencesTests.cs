namespace Sampo.Presentation.Tests;

public class PreferencesTests
{
    [Fact]
    public async Task Start_with_windows_follows_the_registration()
    {
        using var h = new Harness();
        await h.StartAsync();

        h.Main.Preferences.StartWithWindows = true;

        Assert.True(h.Startup.IsEnabled);
        Assert.True(h.Main.Preferences.StartWithWindows);
    }

    [Fact]
    public async Task A_refused_registration_is_reported()
    {
        using var h = new Harness();
        await h.StartAsync();
        h.Startup.Fail = true;

        h.Main.Preferences.StartWithWindows = true;

        Assert.False(h.Main.Preferences.StartWithWindows);
        Assert.Contains("denied", h.Main.ProblemMessage);
    }

    [Fact]
    public async Task About_and_data_folder()
    {
        using var h = new Harness();
        await h.StartAsync();

        Assert.Equal(h.Main.Text.Format(h.Main.Text.Version, "1.2.3"), h.Main.Preferences.VersionText);
        h.Main.Preferences.OpenDataFolderCommand.Execute(null);
        Assert.Equal(Path.GetDirectoryName(h.SettingsPath), Assert.Single(h.Shell.Revealed));
    }

    [Fact]
    public async Task Tray_commands_raise_window_events()
    {
        using var h = new Harness();
        await h.StartAsync();
        var shown = 0;
        var quit = 0;
        h.Main.ShowWindowRequested += (_, _) => shown++;
        h.Main.QuitRequested += (_, _) => quit++;

        h.Main.OpenCommand.Execute(null);
        h.Main.RequestShowWindow();
        h.Main.QuitCommand.Execute(null);

        Assert.Equal((2, 1), (shown, quit));
    }

    [Fact]
    public async Task Theme_is_saved_and_announced()
    {
        using var h = new Harness();
        await h.StartAsync();
        var announced = 0;
        h.Main.PropertyChanged += (_, e) => announced += e.PropertyName == nameof(h.Main.Theme) ? 1 : 0;

        Assert.Equal(0, h.Main.Preferences.ThemeIndex);
        Assert.Equal(3, h.Main.Preferences.ThemeNames.Count);
        h.Main.Preferences.ThemeIndex = 2;

        Assert.Equal("dark", h.Main.Theme);
        Assert.Equal("dark", h.ReadSettingsFile().Ui.Theme);
        Assert.True(announced > 0);

        h.Main.Preferences.ThemeIndex = 0;
        Assert.Equal(string.Empty, h.Main.Theme);
    }
}
