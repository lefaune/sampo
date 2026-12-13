using System.ComponentModel;
using System.Windows.Input;
using Sampo.Core.Engine;
using Sampo.Presentation.Localization;
using Sampo.Presentation.Mvvm;
using Sampo.Presentation.Services;

namespace Sampo.Presentation.ViewModels;

/// <summary>The window and the tray icon: pages, status line, problems, and the tray menu commands.</summary>
public sealed class MainViewModel : ObservableObject, IDisposable
{
    private readonly SampoController _controller;
    private string? _problemMessage;
    private ProblemKind? _problemKind;

    public MainViewModel(
        SampoController controller,
        IStartupRegistration startup,
        IFolderPicker folderPicker,
        IShellLauncher? shell = null,
        string version = "")
    {
        _controller = controller;
        Text = new UiText(controller.Settings.Ui.Language);
        Gallery = new GalleryViewModel(controller, Text, shell);
        Folders = new FoldersViewModel(controller, Text, folderPicker);
        Monitors = new MonitorsViewModel(controller, Text);
        Rotation = new RotationViewModel(controller, Text);
        Preferences = new PreferencesViewModel(controller, Text, startup, shell, version, detail => ShowProblem(Text.Format(Text.ProblemStartup, detail)));

        NextCommand = new RelayCommand(() =>
        {
            _controller.Next();
        });
        TogglePauseCommand = new RelayCommand(() => _controller.SetPaused(!_controller.IsPaused));
        OpenCommand = new RelayCommand(() => ShowWindowRequested?.Invoke(this, EventArgs.Empty));
        QuitCommand = new RelayCommand(() => QuitRequested?.Invoke(this, EventArgs.Empty));
        DismissProblemCommand = new RelayCommand(ClearProblem);

        Text.PropertyChanged += OnLanguageChanged;
        _controller.SettingsChanged += OnSettingsChanged;
        _controller.ScheduleChanged += OnScheduleChanged;
        _controller.ImagesChanged += OnImagesChanged;
        _controller.ScanningChanged += OnScanningChanged;
        _controller.WallpaperChanged += OnWallpaperChanged;
        _controller.MonitorsChanged += OnMonitorsChanged;
        _controller.ProblemOccurred += OnProblem;
        if (_controller.LastProblem is { } problem)
        {
            OnProblem(this, problem);
        }
    }

    public UiText Text { get; }

    public GalleryViewModel Gallery { get; }

    public FoldersViewModel Folders { get; }

    public MonitorsViewModel Monitors { get; }

    public RotationViewModel Rotation { get; }

    public PreferencesViewModel Preferences { get; }

    public ICommand NextCommand { get; }

    public ICommand TogglePauseCommand { get; }

    public ICommand OpenCommand { get; }

    public ICommand QuitCommand { get; }

    public ICommand DismissProblemCommand { get; }

    /// <summary>The tray icon's "Open" was chosen, or a second launch of Sampo asked this one to show itself.</summary>
    public event EventHandler? ShowWindowRequested;

    /// <summary>The tray icon's "Quit" was chosen.</summary>
    public event EventHandler? QuitRequested;

    /// <summary>After the language changed, for texts the window sets in code (tray menu, window title).</summary>
    public event EventHandler? LanguageChanged;

    /// <summary>"light", "dark", or empty to follow Windows.</summary>
    public string Theme => _controller.Settings.Ui.Theme;

    public bool IsPaused => _controller.IsPaused;

    public bool IsScanning => _controller.IsScanning;

    /// <summary>Label of the pause button in the window.</summary>
    public string PauseButtonLabel => IsPaused ? Text.ResumeButton : Text.PauseButton;

    /// <summary>Label of the pause item in the tray menu.</summary>
    public string PauseMenuLabel => IsPaused ? Text.TrayResume : Text.TrayPause;

    /// <summary>"Next change at 14:35", "Paused", "Changes on demand".</summary>
    public string StatusText
    {
        get
        {
            if (_controller.IsScanning && !_controller.HasScanned)
            {
                return Text.StatusScanning;
            }

            if (IsPaused)
            {
                return Text.StatusPaused;
            }

            var next = _controller.Scheduler.NextChangeAt;
            if (next is null)
            {
                return Text.StatusOnDemand;
            }

            var zone = _controller.Time.LocalTimeZone;
            var local = TimeZoneInfo.ConvertTime(next.Value, zone);
            var today = TimeZoneInfo.ConvertTime(_controller.Time.GetUtcNow(), zone).Date;
            return local.Date == today
                ? Text.Format(Text.StatusNextAt, local.ToString("t", Text.Culture))
                : Text.Format(Text.StatusNextOn, local.ToString("ddd t", Text.Culture));
        }
    }

    /// <summary>Tooltip of the tray icon. Windows cuts it at 127 characters.</summary>
    public string TrayToolTip
    {
        get
        {
            var tip = $"Sampo · {StatusText}";
            return tip.Length > 127 ? tip[..127] : tip;
        }
    }

    public string? ProblemMessage
    {
        get => _problemMessage;
        private set
        {
            if (SetProperty(ref _problemMessage, value))
            {
                OnPropertyChanged(nameof(HasProblem));
            }
        }
    }

    public bool HasProblem => _problemMessage is not null;

    /// <summary>Fills every page from the controller. Call after <see cref="SampoController.Start"/>.</summary>
    public void Load()
    {
        Gallery.Reload();
        Folders.Reload();
        Monitors.Reload();
        Rotation.Reload();
        OnStatusChanged();
    }

    /// <summary>For a second launch of Sampo: show the running one instead.</summary>
    public void RequestShowWindow() => ShowWindowRequested?.Invoke(this, EventArgs.Empty);

    public void Dispose()
    {
        Text.PropertyChanged -= OnLanguageChanged;
        _controller.SettingsChanged -= OnSettingsChanged;
        _controller.ScheduleChanged -= OnScheduleChanged;
        _controller.ImagesChanged -= OnImagesChanged;
        _controller.ScanningChanged -= OnScanningChanged;
        _controller.WallpaperChanged -= OnWallpaperChanged;
        _controller.MonitorsChanged -= OnMonitorsChanged;
        _controller.ProblemOccurred -= OnProblem;
    }

    private void ShowProblem(string message, ProblemKind? kind = null)
    {
        _problemKind = kind;
        ProblemMessage = message;
    }

    private void ClearProblem()
    {
        _problemKind = null;
        ProblemMessage = null;
    }

    private void OnProblem(object? sender, Problem problem) => ShowProblem(
        problem.Kind switch
        {
            ProblemKind.NoImages => Text.ProblemNoImages,
            ProblemKind.RotationFailed => Text.Format(Text.ProblemRotationFailed, problem.Detail ?? string.Empty),
            ProblemKind.LoadFailed => Text.Format(Text.ProblemLoadFailed, problem.Detail ?? string.Empty),
            ProblemKind.SaveFailed => Text.Format(Text.ProblemSaveFailed, problem.Detail ?? string.Empty),
            ProblemKind.ImageUnusable => Text.Format(Text.ProblemImageUnusable, problem.Detail ?? string.Empty),
            _ => Text.Format(Text.ProblemImageMissing, problem.Detail ?? string.Empty),
        },
        problem.Kind);

    private void OnSettingsChanged(object? sender, EventArgs e)
    {
        Text.Language = _controller.Settings.Ui.Language;
        Rotation.Reload();
        Monitors.OnModeChanged();
        Gallery.RefreshOnScreen();
        Preferences.RefreshTexts();
        OnPropertyChanged(nameof(Theme));
        OnStatusChanged();
    }

    private void OnScheduleChanged(object? sender, EventArgs e) => OnStatusChanged();

    private void OnImagesChanged(object? sender, EventArgs e)
    {
        Gallery.Reload();
        Folders.Reload();
        Monitors.Reload();
        if (_problemKind == ProblemKind.NoImages && _controller.Library.GetCandidates().Count > 0)
        {
            ClearProblem();
        }
    }

    private void OnScanningChanged(object? sender, EventArgs e)
    {
        OnPropertyChanged(nameof(IsScanning));
        OnStatusChanged();
    }

    private void OnWallpaperChanged(object? sender, IReadOnlyList<WallpaperAssignment> e)
    {
        Gallery.RefreshOnScreen();
        Monitors.RefreshCurrentImages();
        if (_problemKind is ProblemKind.NoImages or ProblemKind.RotationFailed or ProblemKind.ImageMissing or ProblemKind.ImageUnusable)
        {
            ClearProblem();
        }
    }

    private void OnMonitorsChanged(object? sender, EventArgs e)
    {
        Monitors.Reload();
        Gallery.RefreshOnScreen();
    }

    private void OnLanguageChanged(object? sender, PropertyChangedEventArgs e)
    {
        Gallery.RefreshTexts();
        Folders.RefreshTexts();
        Monitors.RefreshTexts();
        Rotation.RefreshTexts();
        Preferences.RefreshTexts();
        OnPropertyChanged(string.Empty);
        LanguageChanged?.Invoke(this, EventArgs.Empty);
    }

    private void OnStatusChanged()
    {
        OnPropertyChanged(nameof(IsPaused));
        OnPropertyChanged(nameof(PauseButtonLabel));
        OnPropertyChanged(nameof(PauseMenuLabel));
        OnPropertyChanged(nameof(StatusText));
        OnPropertyChanged(nameof(TrayToolTip));
    }
}
