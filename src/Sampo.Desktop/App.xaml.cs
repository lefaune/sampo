using System.ComponentModel;
using System.Reflection;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Sampo.Core.Diagnostics;
using Sampo.Core.Display;
using Sampo.Core.Display.Windows;
using Sampo.Core.Persistence;
using Sampo.Core.Scheduling.Windows;
using Sampo.Core.Settings;
using Sampo.Desktop.Services;
using Sampo.Presentation;
using Sampo.Presentation.ViewModels;
using Sampo.Windows;

namespace Sampo.Desktop;

/// <summary>
/// Starts Sampo: one instance per session, the controller, the tray icon, and the window (created when first shown if started with --tray).
/// Closing the window keeps Sampo in the notification area; Quit in the tray menu ends it.
/// Arguments: --tray (no window), --quit (ends the running Sampo, for the installer), --page NAME (first page shown).
/// </summary>
public partial class App : Application
{
    private SingleInstance? _instance;
    private DesktopWallpaperBackend? _backend;
    private WindowsSystemEventSource? _events;
    private SampoController? _controller;
    private MainViewModel? _viewModel;
    private TrayIcon? _tray;
    private MainWindow? _window;
    private string? _firstPage;

    public App()
    {
        AppDomain.CurrentDomain.UnhandledException += (_, e) => WriteCrashLog(e.ExceptionObject);
        UnhandledException += (_, e) => WriteCrashLog(e.Exception);
        TaskScheduler.UnobservedTaskException += (_, e) =>
        {
            WriteCrashLog(e.Exception);
            e.SetObserved();
        };
        InitializeComponent();
    }

    /// <summary>Where an unexpected error is written before Sampo closes, to report it.</summary>
    public static string CrashLogPath =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Sampo", "crash.log");

    private static void WriteCrashLog(object error)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(CrashLogPath)!);
            File.AppendAllText(CrashLogPath, $"{DateTimeOffset.Now:O} Sampo {Version()}{Environment.NewLine}{error}{Environment.NewLine}{Environment.NewLine}");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Nothing more can be done.
        }
    }

    /// <summary>%LOCALAPPDATA%\Sampo\sampo.log: wallpaper changes, skipped files and thumbnail errors.</summary>
    public static DiagnosticLog Log { get; } = new(DiagnosticLog.DefaultPath);

    public static string AssetPath(string name) => Path.Combine(AppContext.BaseDirectory, "Assets", name);

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        try
        {
            Launch();
        }
        catch (Exception ex)
        {
            WriteCrashLog(ex);
            Log.Write($"Startup failed: {ex.GetType().Name} 0x{ex.HResult:X8} {ex.Message}");
            throw;
        }
    }

    private void Launch()
    {
        var arguments = Environment.GetCommandLineArgs();
        if (arguments.Contains(SingleInstance.QuitArgument, StringComparer.OrdinalIgnoreCase))
        {
            // The installer and the uninstaller close the running Sampo before they touch its files.
            SingleInstance.RequestQuit("Sampo", TimeSpan.FromSeconds(10));
            Exit();
            return;
        }

        var queue = DispatcherQueue.GetForCurrentThread();
        _instance = SingleInstance.TryStart("Sampo", () => queue.TryEnqueue(ShowWindow), () => queue.TryEnqueue(Quit));
        if (_instance is null)
        {
            // Another Sampo runs and has been asked to show its window.
            Exit();
            return;
        }

        // The tray icon keeps Sampo alive with no window open.
        DispatcherShutdownMode = DispatcherShutdownMode.OnExplicitShutdown;

        var startInTray = arguments.Contains(StartupRegistration.TrayArgument, StringComparer.OrdinalIgnoreCase);
        _firstPage = ArgumentAfter(arguments, "--page");
        Log.Write($"Sampo {Version()} started on {Environment.OSVersion.VersionString}" + (startInTray ? " (--tray)" : string.Empty));
        _backend = new DesktopWallpaperBackend(Log.Write);
        _events = new WindowsSystemEventSource();
        _controller = new SampoController(
            new LoggingWallpaperBackend(
                new JpegWallpaperBackend(_backend, new WicJpegConverter(), JpegWallpaperBackend.DefaultCacheFolder, Log.Write),
                Log),
            new LibraryStore(LibraryStore.DefaultPath),
            new SettingsStore(SettingsStore.DefaultPath),
            new UiDispatcher(queue),
            _events,
            log: Log.Write);

        var startup = new StartupRegistration(Environment.ProcessPath ?? Path.Combine(AppContext.BaseDirectory, "Sampo.exe"));
        try
        {
            startup.Refresh();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException)
        {
            // Not worth a message at start; the switch in Settings reports errors.
        }

        _controller.Start();
        _viewModel = new MainViewModel(
            _controller,
            startup,
            new Services.FolderPicker(() => EnsureWindow().AppWindow.Id),
            new ShellLauncher(),
            Version());
        _viewModel.Load();
        _viewModel.ShowWindowRequested += (_, _) => ShowWindow();
        _viewModel.QuitRequested += (_, _) => Quit();

        _tray = new TrayIcon(AssetPath("TrayIcon.ico"), _viewModel.TrayToolTip, Log.Write)
        {
            MenuFactory = () => new[]
            {
                new TrayMenuItem(_viewModel.Text.TrayNext, () => _viewModel.NextCommand.Execute(null)),
                new TrayMenuItem(_viewModel.PauseMenuLabel, () => _viewModel.TogglePauseCommand.Execute(null)),
                TrayMenuItem.Separator,
                new TrayMenuItem(_viewModel.Text.TrayOpen, ShowWindow, IsDefault: true),
                TrayMenuItem.Separator,
                new TrayMenuItem(_viewModel.Text.TrayQuit, Quit),
            },
        };
        _tray.Activated += (_, _) => ShowWindow();
        _tray.ShellRestarted += (_, _) => queue.TryEnqueue(() =>
        {
            if (_instance is null)
            {
                return;
            }

            Log.Write("Windows Shell restarted; resetting wallpaper connection.");
            _backend?.Reset();
            _viewModel?.Monitors.Reload();
            _viewModel?.Gallery.RefreshOnScreen();
        });
        _viewModel.PropertyChanged += OnViewModelChanged;

        if (!startInTray)
        {
            ShowWindow();
        }
    }

    private static string? ArgumentAfter(string[] arguments, string name)
    {
        var index = Array.FindIndex(arguments, a => string.Equals(a, name, StringComparison.OrdinalIgnoreCase));
        return index >= 0 && index + 1 < arguments.Length ? arguments[index + 1] : null;
    }

    private static string Version() =>
        typeof(App).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion.Split('+')[0]
        ?? typeof(App).Assembly.GetName().Version?.ToString(3)
        ?? string.Empty;

    private void OnViewModelChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (_tray is not null && _viewModel is not null && (string.IsNullOrEmpty(e.PropertyName) || e.PropertyName == nameof(MainViewModel.TrayToolTip)))
        {
            _tray.ToolTip = _viewModel.TrayToolTip;
        }
    }

    private MainWindow EnsureWindow() => _window ??= new MainWindow(_viewModel!, _firstPage);

    private void ShowWindow()
    {
        if (_instance is null || _viewModel is null)
        {
            return;
        }

        EnsureWindow().ShowAndActivate();
    }

    private void Quit()
    {
        if (_instance is null)
        {
            return;
        }

        _tray?.Dispose();
        _tray = null;
        _window?.CloseForGood();
        _window = null;
        _viewModel?.Dispose();
        _viewModel = null;
        _controller?.Dispose();
        _controller = null;
        _events?.Dispose();
        _events = null;
        _backend?.Dispose();
        _backend = null;
        _instance.Dispose();
        _instance = null;
        Exit();
    }
}
