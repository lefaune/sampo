using System.Windows.Input;
using Sampo.Presentation.Localization;
using Sampo.Presentation.Mvvm;

namespace Sampo.Presentation.ViewModels;

/// <summary>One thumbnail of the gallery.</summary>
public sealed class ImageItemViewModel : ObservableObject
{
    private readonly GalleryViewModel _owner;
    private bool _isFavorite;
    private bool _isExcluded;
    private bool _isOnScreen;

    internal ImageItemViewModel(GalleryViewModel owner, string path, bool isFavorite, bool isExcluded, bool isOnScreen)
    {
        _owner = owner;
        Path = path;
        FileName = System.IO.Path.GetFileName(path);
        Folder = System.IO.Path.GetDirectoryName(path) ?? string.Empty;
        _isFavorite = isFavorite;
        _isExcluded = isExcluded;
        _isOnScreen = isOnScreen;
        ToggleFavoriteCommand = new RelayCommand(() => _owner.SetFavorite(this, !IsFavorite));
        ToggleExcludedCommand = new RelayCommand(() => _owner.SetExcluded(this, !IsExcluded));
        ShowOnAllCommand = new RelayCommand(() => _owner.Show(this, null));
        ShowOnMonitorCommand = new RelayCommand<string>(id => _owner.Show(this, id));
        RevealCommand = new RelayCommand(() => _owner.Reveal(this));
    }

    public string Path { get; }

    public string FileName { get; }

    public string Folder { get; }

    public bool IsFavorite
    {
        get => _isFavorite;
        internal set
        {
            if (SetProperty(ref _isFavorite, value))
            {
                OnPropertyChanged(nameof(FavoriteLabel));
            }
        }
    }

    public bool IsExcluded
    {
        get => _isExcluded;
        internal set
        {
            if (SetProperty(ref _isExcluded, value))
            {
                OnPropertyChanged(nameof(ExcludeLabel));
                OnPropertyChanged(nameof(Opacity));
            }
        }
    }

    /// <summary>Shown on a monitor right now.</summary>
    public bool IsOnScreen
    {
        get => _isOnScreen;
        internal set => SetProperty(ref _isOnScreen, value);
    }

    /// <summary>Excluded images are drawn faded.</summary>
    public double Opacity => IsExcluded ? 0.4 : 1.0;

    public string FavoriteLabel => IsFavorite ? Text.Unfavorite : Text.Favorite;

    public string ExcludeLabel => IsExcluded ? Text.Include : Text.Exclude;

    public ICommand ToggleFavoriteCommand { get; }

    public ICommand ToggleExcludedCommand { get; }

    public ICommand ShowOnAllCommand { get; }

    /// <summary>Takes the monitor id as parameter.</summary>
    public ICommand ShowOnMonitorCommand { get; }

    public ICommand RevealCommand { get; }

    public UiText Text => _owner.Text;

    internal void RefreshTexts()
    {
        OnPropertyChanged(nameof(FavoriteLabel));
        OnPropertyChanged(nameof(ExcludeLabel));
    }
}
