using Sampo.Core.Images;

namespace Sampo.Core.Library;

/// <summary>
/// The user's collection: source folders, the images found in them, favorites, exclusions and history.
/// Not thread-safe; the caller serializes access (the scheduler and the UI run on one dispatcher).
/// </summary>
public sealed class WallpaperLibrary
{
    private readonly List<ImageSource> _sources = new();
    private readonly HashSet<string> _favorites = new(PathComparer.Instance);
    private readonly HashSet<string> _excludedFiles = new(PathComparer.Instance);
    private readonly HashSet<string> _excludedFolders = new(PathComparer.Instance);
    private readonly List<HistoryEntry> _history = new();
    private IReadOnlyList<string> _images = Array.Empty<string>();

    public WallpaperLibrary(int historyCapacity = 500)
    {
        if (historyCapacity < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(historyCapacity));
        }

        HistoryCapacity = historyCapacity;
    }

    public int HistoryCapacity { get; }

    public IReadOnlyList<ImageSource> Sources => _sources;

    /// <summary>All images found by the last <see cref="Refresh"/>, exclusions included.</summary>
    public IReadOnlyList<string> AllImages => _images;

    public IReadOnlyCollection<string> Favorites => _favorites;

    public IReadOnlyCollection<string> ExcludedFiles => _excludedFiles;

    public IReadOnlyCollection<string> ExcludedFolders => _excludedFolders;

    /// <summary>Most recent last.</summary>
    public IReadOnlyList<HistoryEntry> History => _history;

    /// <summary>Raised after anything that should be persisted changes.</summary>
    public event EventHandler? Changed;

    public void AddSource(ImageSource source)
    {
        var normalized = source with { Path = PathComparer.Normalize(source.Path) };
        var index = _sources.FindIndex(s => PathComparer.Instance.Equals(s.Path, normalized.Path));
        if (index >= 0)
        {
            _sources[index] = normalized;
        }
        else
        {
            _sources.Add(normalized);
        }

        OnChanged();
    }

    public bool RemoveSource(string folder)
    {
        var removed = _sources.RemoveAll(s => PathComparer.Instance.Equals(s.Path, PathComparer.Normalize(folder))) > 0;
        if (removed)
        {
            OnChanged();
        }

        return removed;
    }

    /// <summary>Rescans the source folders.</summary>
    public void Refresh(CancellationToken cancellationToken = default)
    {
        _images = ImageScanner.Scan(_sources, cancellationToken);
    }

    /// <summary>Replaces the image list without touching the disk (used by tests and by a background scan).</summary>
    public void SetImages(IEnumerable<string> images)
    {
        var list = images.Select(PathComparer.Normalize).Distinct(PathComparer.Instance).ToList();
        list.Sort(PathComparer.Instance);
        _images = list;
    }

    /// <summary>Images that may be picked: found on disk and not excluded.</summary>
    public IReadOnlyList<string> GetCandidates() => _images.Where(i => !IsExcluded(i)).ToList();

    public bool IsFavorite(string path) => _favorites.Contains(PathComparer.Normalize(path));

    public bool IsExcluded(string path)
    {
        var normalized = PathComparer.Normalize(path);
        return _excludedFiles.Contains(normalized) || _excludedFolders.Any(f => PathComparer.IsUnder(normalized, f));
    }

    public void SetFavorite(string path, bool favorite)
    {
        var normalized = PathComparer.Normalize(path);
        if (favorite ? _favorites.Add(normalized) : _favorites.Remove(normalized))
        {
            OnChanged();
        }
    }

    /// <summary>Excludes or re-includes one file. Excluding a file also drops it from favorites.</summary>
    public void SetFileExcluded(string path, bool excluded)
    {
        var normalized = PathComparer.Normalize(path);
        var changed = excluded ? _excludedFiles.Add(normalized) : _excludedFiles.Remove(normalized);
        if (excluded)
        {
            changed |= _favorites.Remove(normalized);
        }

        if (changed)
        {
            OnChanged();
        }
    }

    public void SetFolderExcluded(string folder, bool excluded)
    {
        var normalized = PathComparer.Normalize(folder);
        if (excluded ? _excludedFolders.Add(normalized) : _excludedFolders.Remove(normalized))
        {
            OnChanged();
        }
    }

    public void AddToHistory(HistoryEntry entry)
    {
        _history.Add(entry with { ImagePath = PathComparer.Normalize(entry.ImagePath) });
        if (_history.Count > HistoryCapacity)
        {
            _history.RemoveRange(0, _history.Count - HistoryCapacity);
        }

        OnChanged();
    }

    public void ClearHistory()
    {
        if (_history.Count > 0)
        {
            _history.Clear();
            OnChanged();
        }
    }

    /// <summary>The <paramref name="count"/> most recently shown distinct images, newest first, all monitors together.</summary>
    public IReadOnlyList<string> RecentImages(int count)
    {
        var result = new List<string>();
        var seen = new HashSet<string>(PathComparer.Instance);
        for (var i = _history.Count - 1; i >= 0 && result.Count < count; i--)
        {
            if (seen.Add(_history[i].ImagePath))
            {
                result.Add(_history[i].ImagePath);
            }
        }

        return result;
    }

    /// <summary>The image shown before the current one on a monitor, for a "previous" button.</summary>
    public HistoryEntry? PreviousOn(string monitorId)
    {
        var onMonitor = _history.Where(h => h.MonitorId == monitorId).ToList();
        return onMonitor.Count >= 2 ? onMonitor[^2] : null;
    }

    /// <summary>Loads persisted state, replacing what is in memory. Raises no event.</summary>
    internal void Restore(LibraryState state)
    {
        _sources.Clear();
        _sources.AddRange(state.Sources.Select(s => s with { Path = PathComparer.Normalize(s.Path) }));
        Reset(_favorites, state.Favorites);
        Reset(_excludedFiles, state.ExcludedFiles);
        Reset(_excludedFolders, state.ExcludedFolders);
        _history.Clear();
        _history.AddRange(state.History.TakeLast(HistoryCapacity));

        static void Reset(HashSet<string> set, IEnumerable<string> values)
        {
            set.Clear();
            foreach (var v in values)
            {
                set.Add(PathComparer.Normalize(v));
            }
        }
    }

    internal LibraryState Snapshot() => new()
    {
        Sources = _sources.ToList(),
        Favorites = _favorites.Order(PathComparer.Instance).ToList(),
        ExcludedFiles = _excludedFiles.Order(PathComparer.Instance).ToList(),
        ExcludedFolders = _excludedFolders.Order(PathComparer.Instance).ToList(),
        History = _history.ToList(),
    };

    private void OnChanged() => Changed?.Invoke(this, EventArgs.Empty);
}
