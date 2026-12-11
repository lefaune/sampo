using System.Collections.ObjectModel;
using System.Windows.Input;
using Sampo.Core.Display;
using Sampo.Core.Engine;
using Sampo.Core.Images;
using Sampo.Core.Settings;
using Sampo.Presentation.Localization;
using Sampo.Presentation.Mvvm;

namespace Sampo.Presentation.ViewModels;

/// <summary>A source folder as a checkbox under a monitor.</summary>
public sealed class FolderChoiceViewModel : ObservableObject
{
    private readonly MonitorViewModel _owner;
    private bool _isChecked;

    internal FolderChoiceViewModel(MonitorViewModel owner, string path, bool isChecked)
    {
        _owner = owner;
        Path = path;
        _isChecked = isChecked;
    }

    public string Path { get; }

    public string Name => System.IO.Path.GetFileName(Path) is { Length: > 0 } name ? name : Path;

    public bool IsChecked
    {
        get => _isChecked;
        set
        {
            if (SetProperty(ref _isChecked, value))
            {
                _owner.SaveFolders();
            }
        }
    }
}

/// <summary>One monitor: its picture now, whether it rotates, and which folders it uses.</summary>
public sealed class MonitorViewModel : ObservableObject
{
    private readonly MonitorsViewModel _owner;
    private readonly MonitorInfo _info;
    private bool _rotate;
    private bool _useChosenFolders;
    private string? _currentImage;

    internal MonitorViewModel(MonitorsViewModel owner, MonitorInfo info, MonitorSettings? settings, IReadOnlyList<string> sources, string? currentImage)
    {
        _owner = owner;
        _info = info;
        _rotate = settings?.Rotate ?? true;
        var chosen = settings?.Folders ?? new List<string>();
        _useChosenFolders = chosen.Count > 0;
        _currentImage = currentImage;
        Folders = new ObservableCollection<FolderChoiceViewModel>(
            sources.Select(s => new FolderChoiceViewModel(this, s, chosen.Contains(s, PathComparer.Instance))));
        NextCommand = new RelayCommand(() => _owner.NextOn(this));
    }

    public string Id => _info.Id;

    /// <summary>1 for the first monitor, as Windows numbers them in Settings.</summary>
    public int Number => _info.Index + 1;

    public string Name => Text.Format(Text.MonitorName, Number);

    public string Details => Text.Format(Text.MonitorDetails, _info.Bounds.Width, _info.Bounds.Height, _info.Bounds.IsPortrait ? Text.Portrait : Text.Landscape);

    public string? CurrentImage
    {
        get => _currentImage;
        internal set => SetProperty(ref _currentImage, value);
    }

    public bool Rotate
    {
        get => _rotate;
        set
        {
            if (SetProperty(ref _rotate, value))
            {
                _owner.Save(this);
            }
        }
    }

    /// <summary>False: images from every folder. True: only the checked <see cref="Folders"/>.</summary>
    public bool UseChosenFolders
    {
        get => _useChosenFolders;
        set
        {
            if (SetProperty(ref _useChosenFolders, value))
            {
                OnPropertyChanged(nameof(UseAllFolders));
                _owner.Save(this);
            }
        }
    }

    public bool UseAllFolders
    {
        get => !_useChosenFolders;
        set => UseChosenFolders = !value;
    }

    public ObservableCollection<FolderChoiceViewModel> Folders { get; }

    public ICommand NextCommand { get; }

    /// <summary>Position in the small map of the monitors, in pixels of <see cref="MonitorsViewModel.MapWidth"/> by <see cref="MonitorsViewModel.MapHeight"/>.</summary>
    public double MapLeft { get; internal set; }

    public double MapTop { get; internal set; }

    public double MapWidth { get; internal set; }

    public double MapHeight { get; internal set; }

    internal ScreenRect Bounds => _info.Bounds;

    internal IReadOnlyList<string> ChosenFolders => _useChosenFolders ? Folders.Where(f => f.IsChecked).Select(f => f.Path).ToList() : Array.Empty<string>();

    public UiText Text => _owner.Text;

    internal void SaveFolders()
    {
        if (_useChosenFolders)
        {
            _owner.Save(this);
        }
    }

    internal void RefreshTexts()
    {
        OnPropertyChanged(nameof(Name));
        OnPropertyChanged(nameof(Details));
    }
}

/// <summary>The monitors page.</summary>
public sealed class MonitorsViewModel : ObservableObject
{
    /// <summary>Size of the map of monitors drawn at the top of the page.</summary>
    public const double MapWidth = 560;

    public const double MapHeight = 180;

    private const double MapGap = 6;

    private readonly SampoController _controller;

    internal MonitorsViewModel(SampoController controller, UiText text)
    {
        _controller = controller;
        Text = text;
    }

    public UiText Text { get; }

    public ObservableCollection<MonitorViewModel> Monitors { get; } = new();

    public bool HasNoMonitors => Monitors.Count == 0;

    /// <summary>Folders per monitor only matter when each monitor gets its own image.</summary>
    public bool FoldersApply => _controller.Settings.Display.Mode == MultiMonitorMode.DifferentPerMonitor;

    public bool ShowFoldersHint => !FoldersApply && Monitors.Count > 1;

    public double MapCanvasWidth => MapWidth;

    public double MapCanvasHeight => MapHeight;

    public void Reload()
    {
        var sources = _controller.Library.Sources.Select(s => s.Path).ToList();
        Monitors.Clear();
        foreach (var info in _controller.GetMonitors())
        {
            Monitors.Add(new MonitorViewModel(this, info, _controller.Settings.MonitorFor(info.Id), sources, _controller.CurrentWallpaper(info.Id)));
        }

        LayOut();
        OnPropertyChanged(nameof(HasNoMonitors));
        OnModeChanged();
    }

    /// <summary>Updates the pictures shown now, without rebuilding the list.</summary>
    public void RefreshCurrentImages()
    {
        foreach (var monitor in Monitors)
        {
            monitor.CurrentImage = _controller.CurrentWallpaper(monitor.Id);
        }
    }

    internal void OnModeChanged()
    {
        OnPropertyChanged(nameof(FoldersApply));
        OnPropertyChanged(nameof(ShowFoldersHint));
    }

    internal void RefreshTexts()
    {
        foreach (var monitor in Monitors)
        {
            monitor.RefreshTexts();
        }
    }

    internal void Save(MonitorViewModel monitor) => _controller.UpdateSettings(s =>
    {
        var entry = s.MonitorFor(monitor.Id);
        if (entry is null)
        {
            entry = new MonitorSettings { Id = monitor.Id };
            s.Monitors.Add(entry);
        }

        entry.Rotate = monitor.Rotate;
        entry.Folders = monitor.ChosenFolders.ToList();
    });

    internal void NextOn(MonitorViewModel monitor)
    {
        _controller.NextOn(monitor.Id);
        RefreshCurrentImages();
    }

    /// <summary>Scales the virtual desktop into the map, keeping proportions, centered.</summary>
    private void LayOut()
    {
        if (Monitors.Count == 0)
        {
            return;
        }

        var left = Monitors.Min(m => m.Bounds.Left);
        var top = Monitors.Min(m => m.Bounds.Top);
        var width = Math.Max(1, Monitors.Max(m => m.Bounds.Right) - left);
        var height = Math.Max(1, Monitors.Max(m => m.Bounds.Bottom) - top);
        var scale = Math.Min(MapWidth / width, MapHeight / height);
        var offsetX = (MapWidth - (width * scale)) / 2;
        var offsetY = (MapHeight - (height * scale)) / 2;
        foreach (var m in Monitors)
        {
            // A small gap so that monitors side by side read as separate tiles.
            m.MapLeft = offsetX + ((m.Bounds.Left - left) * scale) + (MapGap / 2);
            m.MapTop = offsetY + ((m.Bounds.Top - top) * scale) + (MapGap / 2);
            m.MapWidth = Math.Max(1, (m.Bounds.Width * scale) - MapGap);
            m.MapHeight = Math.Max(1, (m.Bounds.Height * scale) - MapGap);
        }
    }
}
