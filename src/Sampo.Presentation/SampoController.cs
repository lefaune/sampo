using Sampo.Core.Display;
using Sampo.Core.Engine;
using Sampo.Core.Images;
using Sampo.Core.Library;
using Sampo.Core.Persistence;
using Sampo.Core.Scheduling;
using Sampo.Core.Selection;
using Sampo.Core.Settings;
using Sampo.Presentation.Services;

namespace Sampo.Presentation;

/// <summary>Something went wrong that the user should hear about.</summary>
public enum ProblemKind
{
    /// <summary>No usable image: no folder, empty folders, or everything excluded.</summary>
    NoImages,

    /// <summary>Windows refused to change the wallpaper.</summary>
    RotationFailed,

    /// <summary>library.json or settings.json could not be read; defaults are used and the file is left as is until the next save.</summary>
    LoadFailed,

    /// <summary>library.json or settings.json could not be written.</summary>
    SaveFailed,

    /// <summary>The image chosen in the gallery is gone.</summary>
    ImageMissing,

    /// <summary>The image chosen in the gallery is not one Windows can draw (it would paint the desktop black).</summary>
    ImageUnusable,
}

public sealed record Problem(ProblemKind Kind, string? Detail = null);

/// <summary>
/// Runs Sampo for the window and the tray icon: owns the library, the settings, the engine and the scheduler.
/// Everything here runs on the UI thread; timer and system events are brought back to it through <see cref="IUiDispatcher"/>.
/// </summary>
public sealed class SampoController : IDisposable
{
    /// <summary>How old the image list may be before a change rescans the folders, in the background.</summary>
    public static readonly TimeSpan RescanAfter = TimeSpan.FromMinutes(10);

    private readonly IWallpaperBackend _backend;
    private readonly LibraryStore _libraryStore;
    private readonly SettingsStore _settingsStore;
    private readonly IUiDispatcher _dispatcher;
    private readonly ISystemEventSource? _events;
    private readonly TimeProvider _time;
    private readonly Func<IReadOnlyList<ImageSource>, CancellationToken, IReadOnlyList<string>> _scan;
    private readonly CancellationTokenSource _shutdown = new();
    private DateTimeOffset _lastScan = DateTimeOffset.MinValue;
    private Task _scanTask = Task.CompletedTask;
    private int _scanGeneration;
    private bool _started;
    private bool _disposed;

    public SampoController(
        IWallpaperBackend backend,
        LibraryStore libraryStore,
        SettingsStore settingsStore,
        IUiDispatcher dispatcher,
        ISystemEventSource? events = null,
        TimeProvider? time = null,
        WallpaperPicker? picker = null,
        Func<string, bool>? isUsable = null,
        Func<IReadOnlyList<ImageSource>, CancellationToken, IReadOnlyList<string>>? scan = null,
        Action<string>? log = null)
    {
        _backend = backend;
        _libraryStore = libraryStore;
        _settingsStore = settingsStore;
        _dispatcher = dispatcher;
        _events = events;
        _time = time ?? TimeProvider.System;
        _scan = scan ?? ((sources, token) => ImageScanner.Scan(sources, token));
        Library = new WallpaperLibrary();
        Settings = new SampoSettings();
        Engine = new WallpaperEngine(backend, Library, picker, Settings.ToEngineOptions(), _time, isUsable, log);
        Scheduler = new RotationScheduler(OnScheduledRotation, Settings, _time, events);
        Scheduler.ScheduleChanged += (_, _) => _dispatcher.Run(() => ScheduleChanged?.Invoke(this, EventArgs.Empty));
    }

    public WallpaperLibrary Library { get; }

    /// <summary>The live settings. Change them with <see cref="UpdateSettings"/> so they are saved and applied.</summary>
    public SampoSettings Settings { get; private set; }

    public WallpaperEngine Engine { get; }

    public RotationScheduler Scheduler { get; }

    public bool IsScanning { get; private set; }

    /// <summary>Completes once the first scan is done and the scheduler runs.</summary>
    public Task Startup { get; private set; } = Task.CompletedTask;

    /// <summary>True once the folders have been scanned at least once.</summary>
    public bool HasScanned { get; private set; }

    public TimeProvider Time => _time;

    public string DataFolder => Path.GetDirectoryName(_settingsStore.FilePath)!;

    /// <summary>After the wallpaper changed, with what was put where.</summary>
    public event EventHandler<IReadOnlyList<WallpaperAssignment>>? WallpaperChanged;

    /// <summary>After a scan replaced the image list.</summary>
    public event EventHandler? ImagesChanged;

    /// <summary>When <see cref="IsScanning"/> changes.</summary>
    public event EventHandler? ScanningChanged;

    /// <summary>After <see cref="Settings"/> changed (from the window, the tray, or pause).</summary>
    public event EventHandler? SettingsChanged;

    /// <summary>When the next planned change may have moved.</summary>
    public event EventHandler? ScheduleChanged;

    /// <summary>When monitors were plugged, unplugged or resized.</summary>
    public event EventHandler? MonitorsChanged;

    public event EventHandler<Problem>? ProblemOccurred;

    /// <summary>The last problem, so a window opened later can still show one met while starting.</summary>
    public Problem? LastProblem { get; private set; }

    /// <summary>Loads the files, starts a scan and the scheduler. Call once, on the UI thread.</summary>
    public void Start()
    {
        if (_started)
        {
            return;
        }

        _started = true;
        try
        {
            _libraryStore.Load(Library);
        }
        catch (Exception ex) when (ex is InvalidDataException or IOException or UnauthorizedAccessException)
        {
            Report(ProblemKind.LoadFailed, ex.Message);
        }

        try
        {
            Settings = _settingsStore.Load();
        }
        catch (Exception ex) when (ex is InvalidDataException or IOException or UnauthorizedAccessException)
        {
            Report(ProblemKind.LoadFailed, ex.Message);
        }

        ApplyToEngine();
        Scheduler.UpdateSettings(Settings);
        Library.Changed += (_, _) => SaveLibrary();
        if (_events is not null)
        {
            _events.Occurred += OnSystemEvent;
        }

        // The first change on logon waits for the scan, so it does not see an empty list.
        _scanTask = RescanAsync();
        Startup = _scanTask.ContinueWith(
            _ => _dispatcher.RunAsync(() =>
            {
                if (!_disposed)
                {
                    Scheduler.Start();
                }
            }),
            TaskScheduler.Default).Unwrap();
    }

    /// <summary>Rescans the folders in the background and replaces the image list on the UI thread.</summary>
    public Task RescanAsync()
    {
        var sources = Library.Sources.ToList();
        var generation = ++_scanGeneration;
        SetScanning(true);
        var token = _shutdown.Token;
        _scanTask = Task.Run(() => _scan(sources, token), token).ContinueWith(
            scan => _dispatcher.RunAsync(() =>
            {
                if (generation != _scanGeneration || token.IsCancellationRequested)
                {
                    // A newer scan was started (a folder was added meanwhile); its result wins.
                    return;
                }

                if (scan.IsCompletedSuccessfully)
                {
                    Library.SetImages(scan.Result);
                    Engine.ForgetUnusable();
                    _lastScan = _time.GetUtcNow();
                    HasScanned = true;
                    ImagesChanged?.Invoke(this, EventArgs.Empty);
                }

                SetScanning(false);
            }),
            TaskScheduler.Default).Unwrap();
        return _scanTask;
    }

    /// <summary>Adds a source folder (or changes its subfolder choice) and rescans.</summary>
    public Task AddSourceAsync(string folder, bool includeSubfolders = true)
    {
        Library.AddSource(new ImageSource(folder, includeSubfolders));
        return RescanAsync();
    }

    /// <summary>Removes a source folder, drops it from the monitors that used it, and rescans.</summary>
    public Task RemoveSourceAsync(string folder)
    {
        if (!Library.RemoveSource(folder))
        {
            return Task.CompletedTask;
        }

        if (Settings.Monitors.Any(m => m.Folders.Contains(folder, PathComparer.Instance)))
        {
            UpdateSettings(s =>
            {
                foreach (var monitor in s.Monitors)
                {
                    monitor.Folders.RemoveAll(f => PathComparer.Instance.Equals(f, PathComparer.Normalize(folder)));
                }
            });
        }

        return RescanAsync();
    }

    /// <summary>Puts new images now, also while paused.</summary>
    public void Next() => Scheduler.RotateNow();

    /// <summary>Puts a new image on one monitor.</summary>
    public void NextOn(string monitorId) => Guard(() =>
    {
        var result = Engine.NextOn(monitorId);
        AfterChange(result is null ? Array.Empty<WallpaperAssignment>() : new[] { result });
    });

    /// <summary>Puts a chosen image on one monitor, or on all of them when <paramref name="monitorId"/> is null.</summary>
    public void Show(string imagePath, string? monitorId = null) => Guard(() =>
    {
        try
        {
            AfterChange(new[] { Engine.Show(imagePath, monitorId) });
        }
        catch (FileNotFoundException)
        {
            Report(ProblemKind.ImageMissing, imagePath);
        }
        catch (UnusableImageException)
        {
            Report(ProblemKind.ImageUnusable, imagePath);
        }
    });

    public bool IsPaused => Settings.Rotation.Paused;

    public void SetPaused(bool paused) => UpdateSettings(s => s.Rotation.Paused = paused);

    /// <summary>Changes the settings, saves them and applies them to the engine and the scheduler.</summary>
    public void UpdateSettings(Action<SampoSettings> change)
    {
        change(Settings);
        Settings.Normalize();
        ApplyToEngine();
        Scheduler.UpdateSettings(Settings);
        try
        {
            _settingsStore.Save(Settings);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Report(ProblemKind.SaveFailed, ex.Message);
        }

        SettingsChanged?.Invoke(this, EventArgs.Empty);
    }

    public IReadOnlyList<MonitorInfo> GetMonitors()
    {
        try
        {
            return _backend.GetMonitors();
        }
        catch (Exception ex) when (ex is System.Runtime.InteropServices.COMException or InvalidOperationException)
        {
            return Array.Empty<MonitorInfo>();
        }
    }

    /// <summary>The image a monitor shows now, as Windows reports it.</summary>
    public string? CurrentWallpaper(string monitorId)
    {
        try
        {
            return _backend.GetWallpaper(monitorId);
        }
        catch (Exception ex) when (ex is System.Runtime.InteropServices.COMException or InvalidOperationException)
        {
            return null;
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _shutdown.Cancel();
        if (_events is not null)
        {
            _events.Occurred -= OnSystemEvent;
        }

        Scheduler.Dispose();
        _shutdown.Dispose();
    }

    private void OnScheduledRotation(RotationReason reason) => _dispatcher.Run(() => Guard(() =>
    {
        if (HasScanned && !IsScanning && _time.GetUtcNow() - _lastScan > RescanAfter)
        {
            // Use the list we have now; the new one is there for the next change.
            _ = RescanAsync();
        }

        AfterChange(Engine.Next());
    }));

    private void AfterChange(IReadOnlyList<WallpaperAssignment> result)
    {
        if (result.Count == 0)
        {
            // Nothing to rotate is not a problem when every monitor is set to keep its image.
            if (Library.GetCandidates().Count == 0)
            {
                Report(ProblemKind.NoImages);
            }

            return;
        }

        if (LastProblem?.Kind is ProblemKind.NoImages or ProblemKind.RotationFailed or ProblemKind.ImageMissing or ProblemKind.ImageUnusable)
        {
            LastProblem = null;
        }

        WallpaperChanged?.Invoke(this, result);
    }

    private void Guard(Action action)
    {
        try
        {
            action();
        }
        catch (Exception ex) when (ex is System.Runtime.InteropServices.COMException or IOException or UnauthorizedAccessException or ArgumentException or InvalidOperationException)
        {
            Report(ProblemKind.RotationFailed, ex.Message);
        }
    }

    private void OnSystemEvent(object? sender, SystemEventKind kind)
    {
        if (kind == SystemEventKind.DisplayChange)
        {
            _dispatcher.Run(() => MonitorsChanged?.Invoke(this, EventArgs.Empty));
        }
    }

    private void ApplyToEngine()
    {
        var options = Settings.ToEngineOptions();
        Engine.Options.Mode = options.Mode;
        Engine.Options.Fit = options.Fit;
        Engine.Options.Monitors = options.Monitors;
    }

    private void SaveLibrary()
    {
        try
        {
            _libraryStore.Save(Library);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Report(ProblemKind.SaveFailed, ex.Message);
        }
    }

    private void SetScanning(bool scanning)
    {
        if (IsScanning != scanning)
        {
            IsScanning = scanning;
            ScanningChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    private void Report(ProblemKind kind, string? detail = null)
    {
        LastProblem = new Problem(kind, detail);
        ProblemOccurred?.Invoke(this, LastProblem);
    }
}
