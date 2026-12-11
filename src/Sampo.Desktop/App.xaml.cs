using System.ComponentModel;
using System.Reflection;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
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
/// Starts Sampo: one instance per session, the controller, the tray icon, and the window (hidden when started with --tray).
/// Closing the window keeps Sampo in the notification area; Quit in the tray menu ends it.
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

    public App()
    {
        InitializeComponent();
    }

    public static string AssetPath(string name) => Path.Combine(AppContext.BaseDirectory, "Assets", name);

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        var queue = DispatcherQueue.GetForCurrentThread();
        _instance = SingleInstance.TryStart("Sampo", () => queue.TryEnqueue(ShowWindow));
        if (_instance is null)
        {
            // Another Sampo runs and has been asked to show its window.
            Exit();
            return;
        }

        // The tray icon keeps Sampo alive with no window open.
        DispatcherShutdownMode = DispatcherShutdownMode.OnExplicitShutdown;

        _backend = new DesktopWallpaperBackend();
        _events = new WindowsSystemEventSource();
        _controller = new SampoController(
            _backend,
            new LibraryStore(LibraryStore.DefaultPath),
            new SettingsStore(SettingsStore.DefaultPath),
            new UiDispatcher(queue),
            _events);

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
            new Services.FolderPicker(() => _window!.AppWindow.Id),
            new ShellLauncher(),
            Version());
        _viewModel.Load();
        _viewModel.ShowWindowRequested += (_, _) => ShowWindow();
        _viewModel.QuitRequested += (_, _) => Quit();

        _window = new MainWindow(_viewModel);

        _tray = new TrayIcon(AssetPath("AppIcon.ico"), _viewModel.TrayToolTip)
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
        _viewModel.PropertyChanged += OnViewModelChanged;

        if (!Environment.GetCommandLineArgs().Contains(StartupRegistration.TrayArgument, StringComparer.OrdinalIgnoreCase))
        {
            ShowWindow();
        }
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

    private void ShowWindow() => _window?.ShowAndActivate();

    private void Quit()
    {
        _tray?.Dispose();
        _tray = null;
        _window?.CloseForGood();
        _viewModel?.Dispose();
        _controller?.Dispose();
        _events?.Dispose();
        _backend?.Dispose();
        _instance?.Dispose();
        Exit();
    }
}
