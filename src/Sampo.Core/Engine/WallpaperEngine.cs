using Sampo.Core.Display;
using Sampo.Core.Images;
using Sampo.Core.Library;
using Sampo.Core.Selection;

namespace Sampo.Core.Engine;

public enum MultiMonitorMode
{
    /// <summary>A different image on each monitor.</summary>
    DifferentPerMonitor,

    /// <summary>The same image on every monitor.</summary>
    SameOnAll,

    /// <summary>One image stretched across all monitors.</summary>
    Span,
}

public sealed class EngineOptions
{
    public MultiMonitorMode Mode { get; set; } = MultiMonitorMode.DifferentPerMonitor;

    /// <summary>Ignored in <see cref="MultiMonitorMode.Span"/>, which always uses <see cref="WallpaperFit.Span"/>.</summary>
    public WallpaperFit Fit { get; set; } = WallpaperFit.Fill;
}

/// <summary>An image applied to a monitor, or to all of them (<see cref="WallpaperEngine.AllMonitors"/>).</summary>
public sealed record WallpaperAssignment(string MonitorId, string ImagePath);

/// <summary>
/// Changes wallpapers. The scheduler (step 2) and the UI (step 3) call it; it does not run timers itself.
/// </summary>
public sealed class WallpaperEngine
{
    /// <summary>Monitor id used in history when one image covers every monitor.</summary>
    public const string AllMonitors = "*";

    private const int MaxMissingRetries = 5;

    private readonly IWallpaperBackend _backend;
    private readonly WallpaperPicker _picker;
    private readonly TimeProvider _time;
    private readonly Func<string, bool> _fileExists;

    public WallpaperEngine(
        IWallpaperBackend backend,
        WallpaperLibrary library,
        WallpaperPicker? picker = null,
        EngineOptions? options = null,
        TimeProvider? time = null,
        Func<string, bool>? fileExists = null)
    {
        _backend = backend;
        Library = library;
        _picker = picker ?? new WallpaperPicker();
        Options = options ?? new EngineOptions();
        _time = time ?? TimeProvider.System;
        _fileExists = fileExists ?? File.Exists;
    }

    public WallpaperLibrary Library { get; }

    public EngineOptions Options { get; }

    /// <summary>Puts new random images on every monitor. Returns nothing when there is no usable image.</summary>
    public IReadOnlyList<WallpaperAssignment> Next()
    {
        var monitors = _backend.GetMonitors();
        if (monitors.Count == 0)
        {
            return Array.Empty<WallpaperAssignment>();
        }

        if (Options.Mode == MultiMonitorMode.DifferentPerMonitor && monitors.Count > 1)
        {
            var images = PickExisting(monitors.Count);
            if (images.Count == 0)
            {
                return Array.Empty<WallpaperAssignment>();
            }

            _backend.SetFit(Options.Fit);
            return monitors.Select((m, i) => Apply(m.Id, images[i])).ToList();
        }

        var image = PickExisting(1);
        if (image.Count == 0)
        {
            return Array.Empty<WallpaperAssignment>();
        }

        _backend.SetFit(Options.Mode == MultiMonitorMode.Span ? WallpaperFit.Span : Options.Fit);
        return new[] { Apply(monitors.Count == 1 ? monitors[0].Id : AllMonitors, image[0]) };
    }

    /// <summary>Puts a new random image on one monitor only. Not available in Span or SameOnAll modes, where it changes all of them.</summary>
    public WallpaperAssignment? NextOn(string monitorId)
    {
        if (Options.Mode != MultiMonitorMode.DifferentPerMonitor)
        {
            return Next().FirstOrDefault();
        }

        // Do not pick what another monitor is showing right now.
        var shownElsewhere = _backend.GetMonitors()
            .Where(m => m.Id != monitorId)
            .Select(m => _backend.GetWallpaper(m.Id))
            .OfType<string>()
            .ToHashSet(PathComparer.Instance);

        var image = PickExisting(1, shownElsewhere);
        if (image.Count == 0)
        {
            return null;
        }

        _backend.SetFit(Options.Fit);
        return Apply(monitorId, image[0]);
    }

    /// <summary>Shows a chosen image (from the UI or the history), on one monitor or on all.</summary>
    public WallpaperAssignment Show(string imagePath, string? monitorId = null)
    {
        if (!_fileExists(imagePath))
        {
            throw new FileNotFoundException("The image no longer exists.", imagePath);
        }

        var span = Options.Mode == MultiMonitorMode.Span;
        _backend.SetFit(span ? WallpaperFit.Span : Options.Fit);
        return Apply(span || monitorId is null ? AllMonitors : monitorId, imagePath);
    }

    private IReadOnlyList<string> PickExisting(int count, IReadOnlySet<string>? avoid = null)
    {
        var missing = new HashSet<string>(PathComparer.Instance);
        for (var attempt = 0; attempt <= MaxMissingRetries; attempt++)
        {
            var candidates = Library.GetCandidates().Where(c => !missing.Contains(c)).ToList();
            if (avoid is { Count: > 0 })
            {
                var filtered = candidates.Where(c => !avoid.Contains(c)).ToList();
                if (filtered.Count > 0)
                {
                    candidates = filtered;
                }
            }

            var picked = _picker.Pick(candidates, count, Library.IsFavorite, Library.RecentImages(_picker.Options.AvoidRecentCount));
            var gone = picked.Where(p => !_fileExists(p)).ToList();
            if (gone.Count == 0)
            {
                return picked;
            }

            missing.UnionWith(gone);
        }

        return Array.Empty<string>();
    }

    private WallpaperAssignment Apply(string monitorId, string imagePath)
    {
        _backend.SetWallpaper(monitorId == AllMonitors ? null : monitorId, imagePath);
        Library.AddToHistory(new HistoryEntry(imagePath, monitorId, _time.GetUtcNow()));
        return new WallpaperAssignment(monitorId, PathComparer.Normalize(imagePath));
    }
}
