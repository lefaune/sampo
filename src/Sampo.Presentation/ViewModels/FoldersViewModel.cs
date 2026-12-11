using System.Collections.ObjectModel;
using System.Windows.Input;
using Sampo.Core.Images;
using Sampo.Presentation.Localization;
using Sampo.Presentation.Mvvm;
using Sampo.Presentation.Services;

namespace Sampo.Presentation.ViewModels;

/// <summary>A source folder in the list.</summary>
public sealed class SourceFolderViewModel : ObservableObject
{
    private readonly FoldersViewModel _owner;
    private bool _includeSubfolders;

    internal SourceFolderViewModel(FoldersViewModel owner, ImageSource source, int imageCount, bool exists)
    {
        _owner = owner;
        Path = source.Path;
        _includeSubfolders = source.IncludeSubfolders;
        ImageCount = imageCount;
        Exists = exists;
        RemoveCommand = new RelayCommand(() => _owner.Remove(this));
    }

    public string Path { get; }

    public UiText Text => _owner.Text;

    public string Name => System.IO.Path.GetFileName(Path) is { Length: > 0 } name ? name : Path;

    public int ImageCount { get; }

    public bool Exists { get; }

    public string Details => Exists ? _owner.Text.Format(_owner.Text.FolderImageCount, ImageCount) : _owner.Text.FolderMissing;

    public bool IncludeSubfolders
    {
        get => _includeSubfolders;
        set
        {
            if (SetProperty(ref _includeSubfolders, value))
            {
                _owner.SetIncludeSubfolders(this, value);
            }
        }
    }

    public ICommand RemoveCommand { get; }
}

/// <summary>A folder whose images are never picked.</summary>
public sealed class ExcludedFolderViewModel
{
    internal ExcludedFolderViewModel(FoldersViewModel owner, string path)
    {
        Path = path;
        Text = owner.Text;
        IncludeAgainCommand = new RelayCommand(() => owner.IncludeAgain(this));
    }

    public string Path { get; }

    public UiText Text { get; }

    public ICommand IncludeAgainCommand { get; }
}

/// <summary>The source folders and the excluded folders.</summary>
public sealed class FoldersViewModel : ObservableObject
{
    private readonly SampoController _controller;
    private readonly IFolderPicker _picker;
    private readonly Func<string, bool> _directoryExists;

    internal FoldersViewModel(SampoController controller, UiText text, IFolderPicker picker, Func<string, bool>? directoryExists = null)
    {
        _controller = controller;
        Text = text;
        _picker = picker;
        _directoryExists = directoryExists ?? Directory.Exists;
        AddFolderCommand = new AsyncRelayCommand(AddFolderAsync);
        AddExcludedFolderCommand = new AsyncRelayCommand(AddExcludedFolderAsync);
        RescanCommand = new AsyncRelayCommand(() => _controller.RescanAsync());
    }

    public UiText Text { get; }

    public ObservableCollection<SourceFolderViewModel> Sources { get; } = new();

    public ObservableCollection<ExcludedFolderViewModel> ExcludedFolders { get; } = new();

    public bool HasNoSources => Sources.Count == 0;

    public bool HasNoExcludedFolders => ExcludedFolders.Count == 0;

    public AsyncRelayCommand AddFolderCommand { get; }

    public AsyncRelayCommand AddExcludedFolderCommand { get; }

    public AsyncRelayCommand RescanCommand { get; }

    /// <summary>The last add, remove or subfolder change, for tests.</summary>
    internal Task LastChange { get; private set; } = Task.CompletedTask;

    public void Reload()
    {
        var library = _controller.Library;
        Sources.Clear();
        foreach (var source in library.Sources)
        {
            var count = library.AllImages.Count(i => PathComparer.IsUnder(i, source.Path)
                && (source.IncludeSubfolders || PathComparer.Instance.Equals(System.IO.Path.GetDirectoryName(i), source.Path)));
            Sources.Add(new SourceFolderViewModel(this, source, count, _directoryExists(source.Path)));
        }

        ExcludedFolders.Clear();
        foreach (var folder in library.ExcludedFolders.Order(PathComparer.Instance))
        {
            ExcludedFolders.Add(new ExcludedFolderViewModel(this, folder));
        }

        OnPropertyChanged(nameof(HasNoSources));
        OnPropertyChanged(nameof(HasNoExcludedFolders));
    }

    internal void RefreshTexts() => Reload();

    internal void Remove(SourceFolderViewModel folder)
    {
        LastChange = _controller.RemoveSourceAsync(folder.Path);
        Reload();
    }

    internal void SetIncludeSubfolders(SourceFolderViewModel folder, bool include) =>
        LastChange = _controller.AddSourceAsync(folder.Path, include);

    internal void IncludeAgain(ExcludedFolderViewModel folder)
    {
        _controller.Library.SetFolderExcluded(folder.Path, false);
        Reload();
    }

    private async Task AddFolderAsync()
    {
        var folder = await _picker.PickFolderAsync();
        if (string.IsNullOrWhiteSpace(folder))
        {
            return;
        }

        LastChange = _controller.AddSourceAsync(folder);
        Reload();
        await LastChange;
    }

    private async Task AddExcludedFolderAsync()
    {
        var folder = await _picker.PickFolderAsync();
        if (string.IsNullOrWhiteSpace(folder))
        {
            return;
        }

        _controller.Library.SetFolderExcluded(folder, true);
        Reload();
    }
}
