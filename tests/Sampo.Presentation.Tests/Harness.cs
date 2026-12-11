using Microsoft.Extensions.Time.Testing;
using Sampo.Core.Display;
using Sampo.Core.Images;
using Sampo.Core.Persistence;
using Sampo.Core.Selection;
using Sampo.Core.Settings;
using Sampo.Presentation.Services;
using Sampo.Presentation.ViewModels;

namespace Sampo.Presentation.Tests;

internal sealed class InlineDispatcher : IUiDispatcher
{
    public bool HasAccess => true;

    public void Post(Action action) => action();
}

internal sealed class FakeBackend : IWallpaperBackend
{
    public List<MonitorInfo> Monitors { get; } = new();

    public Dictionary<string, string> Shown { get; } = new();

    public int SetCount { get; private set; }

    public bool Fail { get; set; }

    public IReadOnlyList<MonitorInfo> GetMonitors() => Monitors;

    public void SetWallpaper(string? monitorId, string imagePath)
    {
        if (Fail)
        {
            throw new InvalidOperationException("refused");
        }

        SetCount++;
        foreach (var m in Monitors.Where(m => monitorId is null || m.Id == monitorId))
        {
            Shown[m.Id] = imagePath;
        }
    }

    public string? GetWallpaper(string monitorId) => Shown.GetValueOrDefault(monitorId);

    public void SetFit(WallpaperFit fit)
    {
    }
}

internal sealed class FakeEvents : Sampo.Core.Scheduling.ISystemEventSource
{
    public event EventHandler<Sampo.Core.Scheduling.SystemEventKind>? Occurred;

    public void Raise(Sampo.Core.Scheduling.SystemEventKind kind) => Occurred?.Invoke(this, kind);

    public void Start()
    {
    }

    public void Dispose()
    {
    }
}

internal sealed class FakeStartup : IStartupRegistration
{
    public bool IsEnabled { get; set; }

    public bool Fail { get; set; }

    public void SetEnabled(bool enabled)
    {
        if (Fail)
        {
            throw new UnauthorizedAccessException("denied");
        }

        IsEnabled = enabled;
    }
}

internal sealed class FakePicker : IFolderPicker
{
    public Queue<string?> Answers { get; } = new();

    public Task<string?> PickFolderAsync() => Task.FromResult(Answers.Count > 0 ? Answers.Dequeue() : null);
}

internal sealed class FakeShell : IShellLauncher
{
    public List<string> Revealed { get; } = new();

    public void Reveal(string path) => Revealed.Add(path);
}

/// <summary>A controller and a main view-model on temporary files, with fake monitors and a fake disk.</summary>
internal sealed class Harness : IDisposable
{
    private readonly string _dir;

    public Harness(int monitors = 2)
    {
        _dir = Path.Combine(Path.GetTempPath(), "sampo-ui-tests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_dir);
        for (var i = 0; i < monitors; i++)
        {
            Backend.Monitors.Add(new MonitorInfo($"m{i}", i, new ScreenRect(i * 1920, 0, (i + 1) * 1920, 1080)));
        }

        LibraryPath = Path.Combine(_dir, "library.json");
        SettingsPath = Path.Combine(_dir, "settings.json");
    }

    public static string Root { get; } = PathComparer.Normalize(Path.Combine(Path.GetTempPath(), "sampo-virtual-ui"));

    public FakeBackend Backend { get; } = new();

    public FakeTimeProvider Time { get; } = new(new DateTimeOffset(2026, 12, 11, 9, 0, 0, TimeSpan.Zero));

    public FakeStartup Startup { get; } = new();

    public FakeEvents Events { get; } = new();

    public FakePicker Picker { get; } = new();

    public FakeShell Shell { get; } = new();

    /// <summary>What a scan finds, by source folder.</summary>
    public Dictionary<string, List<string>> Disk { get; } = new(PathComparer.Instance);

    public string LibraryPath { get; }

    public string SettingsPath { get; }

    public SampoController Controller { get; private set; } = null!;

    public MainViewModel Main { get; private set; } = null!;

    public static string P(params string[] parts) => PathComparer.Normalize(Path.Combine(new[] { Root }.Concat(parts).ToArray()));

    public List<string> AddFolderOnDisk(string name, int count)
    {
        var images = Enumerable.Range(0, count).Select(i => P(name, $"{name}{i:D2}.jpg")).ToList();
        Disk[P(name)] = images;
        return images;
    }

    public void SaveSettings(Action<SampoSettings> change)
    {
        var settings = new SampoSettings();
        change(settings);
        new SettingsStore(SettingsPath).Save(settings);
    }

    public async Task<Harness> StartAsync(Action<Sampo.Core.Library.WallpaperLibrary>? seed = null)
    {
        if (seed is not null)
        {
            var library = new Sampo.Core.Library.WallpaperLibrary();
            seed(library);
            new LibraryStore(LibraryPath).Save(library);
        }

        Controller = new SampoController(
            Backend,
            new LibraryStore(LibraryPath),
            new SettingsStore(SettingsPath),
            new InlineDispatcher(),
            events: Events,
            time: Time,
            picker: new WallpaperPicker(new Random(7)),
            isUsable: IsUsable,
            scan: Scan);
        Controller.Start();
        await Controller.Startup;
        Main = new MainViewModel(Controller, Startup, Picker, Shell, "1.2.3");
        Main.Load();
        return this;
    }

    /// <summary>Whether a file can become a wallpaper. Every virtual path can, unless a test says otherwise.</summary>
    public Func<string, bool> IsUsable { get; set; } = _ => true;

    public SampoSettings ReadSettingsFile() => new SettingsStore(SettingsPath).Load();

    public void Dispose()
    {
        Main?.Dispose();
        Controller?.Dispose();
        try
        {
            Directory.Delete(_dir, recursive: true);
        }
        catch (IOException)
        {
        }
    }

    private IReadOnlyList<string> Scan(IReadOnlyList<ImageSource> sources, CancellationToken token) =>
        sources.SelectMany(s => Disk.GetValueOrDefault(s.Path) ?? new List<string>())
            .Concat(sources.Where(s => s.IncludeSubfolders).SelectMany(s => Disk.Where(d => !PathComparer.Instance.Equals(d.Key, s.Path) && PathComparer.IsUnder(d.Key, s.Path)).SelectMany(d => d.Value)))
            .Distinct(PathComparer.Instance)
            .ToList();
}
