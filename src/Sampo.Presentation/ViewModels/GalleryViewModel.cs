using System.Collections.ObjectModel;
using Sampo.Core.Engine;
using Sampo.Core.Images;
using Sampo.Presentation.Localization;
using Sampo.Presentation.Mvvm;
using Sampo.Presentation.Services;

namespace Sampo.Presentation.ViewModels;

public enum GalleryFilter
{
    All,
    Favorites,
    Excluded,
    Recent,
}

/// <summary>A monitor as a choice in a menu ("Show on monitor 2").</summary>
public sealed record MonitorChoice(string Id, string Label);

/// <summary>The thumbnails: filter, search, favorites, exclusions, and showing an image now.</summary>
public sealed class GalleryViewModel : ObservableObject
{
    /// <summary>How many recently shown images the Recent filter lists.</summary>
    public const int RecentCount = 200;

    private readonly SampoController _controller;
    private readonly IShellLauncher? _shell;
    private ObservableCollection<ImageItemViewModel> _items = new();
    private GalleryFilter _filter;
    private string _searchText = string.Empty;
    private int _folderIndex;
    private double _thumbnailSize = 180;
    private IReadOnlyList<string> _folders = Array.Empty<string>();
    private IReadOnlyList<MonitorChoice> _monitors = Array.Empty<MonitorChoice>();
    private HashSet<string> _onScreen = new(PathComparer.Instance);

    internal GalleryViewModel(SampoController controller, UiText text, IShellLauncher? shell)
    {
        _controller = controller;
        Text = text;
        _shell = shell;
    }

    public UiText Text { get; }

    public ObservableCollection<ImageItemViewModel> Items
    {
        get => _items;
        private set => SetProperty(ref _items, value);
    }

    public GalleryFilter Filter
    {
        get => _filter;
        set
        {
            if (SetProperty(ref _filter, value))
            {
                OnPropertyChanged(nameof(FilterIndex));
                Reload();
            }
        }
    }

    /// <summary>For a segmented control: 0 all, 1 favorites, 2 excluded, 3 recent.</summary>
    public int FilterIndex
    {
        get => (int)_filter;
        set
        {
            if (Enum.IsDefined(typeof(GalleryFilter), value))
            {
                Filter = (GalleryFilter)value;
            }
        }
    }

    public IReadOnlyList<string> FilterNames => new[] { Text.FilterAll, Text.FilterFavorites, Text.FilterExcluded, Text.FilterRecent };

    public string SearchText
    {
        get => _searchText;
        set
        {
            if (SetProperty(ref _searchText, value ?? string.Empty))
            {
                Reload();
            }
        }
    }

    /// <summary>"All folders", then each source folder.</summary>
    public IReadOnlyList<string> FolderNames => new[] { Text.AllFolders }.Concat(_folders.Select(DisplayName)).ToList();

    /// <summary>0 for all folders, otherwise the source folder at index - 1.</summary>
    public int FolderIndex
    {
        get => _folderIndex;
        set
        {
            if (value >= 0 && value <= _folders.Count && SetProperty(ref _folderIndex, value))
            {
                Reload();
            }
        }
    }

    public double ThumbnailSize
    {
        get => _thumbnailSize;
        set => SetProperty(ref _thumbnailSize, Math.Clamp(value, 100, 360));
    }

    /// <summary>The monitors, for "show on monitor N" in an image's menu. Empty with one monitor or a single image for all.</summary>
    public IReadOnlyList<MonitorChoice> Monitors
    {
        get => _monitors;
        private set => SetProperty(ref _monitors, value);
    }

    public string Summary
    {
        get
        {
            var all = _controller.Library.AllImages;
            var excluded = all.Count(_controller.Library.IsExcluded);
            var favorites = all.Count(_controller.Library.IsFavorite);
            return Text.Format(Text.GallerySummary, all.Count, favorites, excluded);
        }
    }

    public bool IsEmpty => Items.Count == 0;

    public string EmptyText => _controller.Library.Sources.Count == 0 ? Text.GalleryNoFolder : Text.GalleryEmpty;

    /// <summary>Builds the list again from the library.</summary>
    public void Reload()
    {
        var library = _controller.Library;
        _folders = library.Sources.Select(s => s.Path).ToList();
        if (_folderIndex > _folders.Count)
        {
            _folderIndex = 0;
        }

        IEnumerable<string> images = _filter switch
        {
            GalleryFilter.Favorites => library.AllImages.Where(library.IsFavorite),
            GalleryFilter.Excluded => library.AllImages.Where(library.IsExcluded),
            GalleryFilter.Recent => library.RecentImages(RecentCount).Where(p => library.AllImages.Contains(p, PathComparer.Instance)),
            _ => library.AllImages,
        };

        if (_folderIndex > 0)
        {
            var folder = _folders[_folderIndex - 1];
            images = images.Where(p => PathComparer.IsUnder(p, folder));
        }

        if (!string.IsNullOrWhiteSpace(_searchText))
        {
            var search = _searchText.Trim();
            images = images.Where(p => p.Contains(search, StringComparison.CurrentCultureIgnoreCase));
        }

        RefreshOnScreen();
        Items = new ObservableCollection<ImageItemViewModel>(
            images.Select(p => new ImageItemViewModel(this, p, library.IsFavorite(p), library.IsExcluded(p), _onScreen.Contains(p))));
        OnPropertyChanged(nameof(FolderNames));
        OnPropertyChanged(nameof(FolderIndex));
        OnCountsChanged();
    }

    /// <summary>Updates which thumbnails are marked as shown now, without rebuilding the list.</summary>
    public void RefreshOnScreen()
    {
        var monitors = _controller.GetMonitors();
        _onScreen = monitors.Select(m => _controller.CurrentWallpaper(m.Id)).OfType<string>().Select(PathComparer.Normalize).ToHashSet(PathComparer.Instance);
        foreach (var item in _items)
        {
            item.IsOnScreen = _onScreen.Contains(item.Path);
        }

        Monitors = monitors.Count > 1 && _controller.Settings.Display.Mode == MultiMonitorMode.DifferentPerMonitor
            ? monitors.Select(m => new MonitorChoice(m.Id, Text.Format(Text.ShowOnMonitor, m.Index + 1))).ToList()
            : Array.Empty<MonitorChoice>();
    }

    internal void RefreshTexts()
    {
        OnPropertyChanged(nameof(FilterNames));
        OnPropertyChanged(nameof(FilterIndex));
        OnPropertyChanged(nameof(FolderNames));
        OnPropertyChanged(nameof(FolderIndex));
        OnCountsChanged();
        RefreshOnScreen();
        foreach (var item in _items)
        {
            item.RefreshTexts();
        }
    }

    internal void SetFavorite(ImageItemViewModel item, bool favorite)
    {
        _controller.Library.SetFavorite(item.Path, favorite);
        item.IsFavorite = _controller.Library.IsFavorite(item.Path);
        if (_filter == GalleryFilter.Favorites && !item.IsFavorite)
        {
            Items.Remove(item);
        }

        OnCountsChanged();
    }

    internal void SetExcluded(ImageItemViewModel item, bool excluded)
    {
        _controller.Library.SetFileExcluded(item.Path, excluded);
        item.IsExcluded = _controller.Library.IsExcluded(item.Path);
        item.IsFavorite = _controller.Library.IsFavorite(item.Path);
        if ((_filter == GalleryFilter.Excluded && !item.IsExcluded) || (_filter == GalleryFilter.Favorites && !item.IsFavorite))
        {
            Items.Remove(item);
        }

        OnCountsChanged();
    }

    internal void Show(ImageItemViewModel item, string? monitorId)
    {
        _controller.Show(item.Path, monitorId);
        RefreshOnScreen();
    }

    internal void Reveal(ImageItemViewModel item) => _shell?.Reveal(item.Path);

    private static string DisplayName(string folder)
    {
        var name = Path.GetFileName(folder);
        return string.IsNullOrEmpty(name) ? folder : name;
    }

    private void OnCountsChanged()
    {
        OnPropertyChanged(nameof(Summary));
        OnPropertyChanged(nameof(IsEmpty));
        OnPropertyChanged(nameof(EmptyText));
    }
}
