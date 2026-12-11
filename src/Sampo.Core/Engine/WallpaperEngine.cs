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

    /// <summary>Per-monitor choices by monitor id. A monitor that is not listed rotates from every folder.</summary>
    public IReadOnlyDictionary<string, MonitorOptions> Monitors { get; set; } = new Dictionary<string, MonitorOptions>();

    internal MonitorOptions For(string monitorId) => Monitors.TryGetValue(monitorId, out var o) ? o : MonitorOptions.Default;
}

/// <summary>What one monitor shows.</summary>
/// <param name="Rotate">False keeps the monitor's image as it is when the others change.</param>
/// <param name="Folders">Folders its images come from (each with its subfolders); empty means every source.</param>
public sealed record MonitorOptions(bool Rotate, IReadOnlyList<string> Folders)
{
    public static readonly MonitorOptions Default = new(true, Array.Empty<string>());

    internal bool Accepts(string imagePath) => Folders.Count == 0 || Folders.Any(f => PathComparer.IsUnder(imagePath, f));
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

    /// <summary>How many times a pick is redrawn when it lands on files that are gone or are not usable images.</summary>
    private const int MaxMissingRetries = 20;

    private readonly IWallpaperBackend _backend;
    private readonly WallpaperPicker _picker;
    private readonly TimeProvider _time;
    private readonly Func<string, bool> _isUsable;
    private readonly Action<string>? _log;

    // Files found unusable this session (deleted, or not an image Windows can draw): not picked again.
    private readonly HashSet<string> _unusable = new(PathComparer.Instance);

    public WallpaperEngine(
        IWallpaperBackend backend,
        WallpaperLibrary library,
        WallpaperPicker? picker = null,
        EngineOptions? options = null,
        TimeProvider? time = null,
        Func<string, bool>? isUsable = null,
        Action<string>? log = null)
    {
        _backend = backend;
        Library = library;
        _picker = picker ?? new WallpaperPicker();
        Options = options ?? new EngineOptions();
        _time = time ?? TimeProvider.System;
        _isUsable = isUsable ?? ImageFile.IsUsableWallpaper;
        _log = log;
    }

    public WallpaperLibrary Library { get; }

    public EngineOptions Options { get; }

    /// <summary>
    /// Puts new random images on every monitor that rotates. Returns nothing when there is no usable image.
    /// Monitors set not to rotate keep their image, except in <see cref="MultiMonitorMode.Span"/>, where one image covers all.
    /// </summary>
    public IReadOnlyList<WallpaperAssignment> Next()
    {
        var monitors = _backend.GetMonitors();
        if (monitors.Count == 0)
        {
            return Array.Empty<WallpaperAssignment>();
        }

        var rotating = Options.Mode == MultiMonitorMode.Span
            ? monitors.ToList()
            : monitors.Where(m => Options.For(m.Id).Rotate).ToList();
        if (rotating.Count == 0)
        {
            return Array.Empty<WallpaperAssignment>();
        }

        var everyMonitor = rotating.Count == monitors.Count;

        if (Options.Mode == MultiMonitorMode.DifferentPerMonitor && monitors.Count > 1)
        {
            var images = rotating.All(m => Options.For(m.Id).Folders.Count == 0)
                ? PickExisting(rotating.Count)
                : PickPerMonitor(rotating);
            if (images.Count == 0)
            {
                return Array.Empty<WallpaperAssignment>();
            }

            _backend.SetFit(Options.Fit);
            return rotating.Select((m, i) => Apply(m.Id, images[i])).ToList();
        }

        var image = PickExisting(1);
        if (image.Count == 0)
        {
            return Array.Empty<WallpaperAssignment>();
        }

        _backend.SetFit(Options.Mode == MultiMonitorMode.Span ? WallpaperFit.Span : Options.Fit);
        if (monitors.Count == 1)
        {
            return new[] { Apply(monitors[0].Id, image[0]) };
        }

        return everyMonitor
            ? new[] { Apply(AllMonitors, image[0]) }
            : rotating.Select(m => Apply(m.Id, image[0])).ToList();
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

        var image = PickExisting(1, shownElsewhere, Options.For(monitorId).Accepts);
        if (image.Count == 0)
        {
            image = PickExisting(1, shownElsewhere);
        }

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
        if (!_isUsable(imagePath))
        {
            _log?.Invoke($"Not shown, not a usable image: {imagePath}");
            throw File.Exists(imagePath)
                ? new UnusableImageException(imagePath)
                : new FileNotFoundException("The image no longer exists.", imagePath);
        }

        var span = Options.Mode == MultiMonitorMode.Span;
        _backend.SetFit(span ? WallpaperFit.Span : Options.Fit);
        return Apply(span || monitorId is null ? AllMonitors : monitorId, imagePath);
    }

    /// <summary>One image per monitor from its own folders, all different when there are enough.</summary>
    private IReadOnlyList<string> PickPerMonitor(IReadOnlyList<MonitorInfo> monitors)
    {
        var picked = new List<string>(monitors.Count);
        var used = new HashSet<string>(PathComparer.Instance);
        foreach (var monitor in monitors)
        {
            var image = PickExisting(1, used, Options.For(monitor.Id).Accepts);
            if (image.Count == 0)
            {
                // Nothing in this monitor's folders: fall back to every folder rather than leave it out.
                image = PickExisting(1, used);
            }

            if (image.Count == 0)
            {
                return Array.Empty<string>();
            }

            picked.Add(image[0]);
            used.Add(image[0]);
        }

        return picked;
    }

    private IReadOnlyList<string> PickExisting(int count, IReadOnlySet<string>? avoid = null, Func<string, bool>? accepts = null)
    {
        for (var attempt = 0; attempt <= MaxMissingRetries; attempt++)
        {
            var candidates = Library.GetCandidates().Where(c => !_unusable.Contains(c) && (accepts is null || accepts(c))).ToList();
            if (avoid is { Count: > 0 })
            {
                var filtered = candidates.Where(c => !avoid.Contains(c)).ToList();
                if (filtered.Count > 0)
                {
                    candidates = filtered;
                }
            }

            var picked = _picker.Pick(candidates, count, Library.IsFavorite, Library.RecentImages(_picker.Options.AvoidRecentCount));
            var gone = picked.Where(p => !_isUsable(p)).ToList();
            if (gone.Count == 0)
            {
                return picked;
            }

            foreach (var path in gone)
            {
                _log?.Invoke($"Skipped, missing or not an image Windows can draw: {path}");
            }

            _unusable.UnionWith(gone);
        }

        return Array.Empty<string>();
    }

    /// <summary>Forgets the files found unusable, after a new scan: they may have been fixed or replaced.</summary>
    public void ForgetUnusable() => _unusable.Clear();

    private WallpaperAssignment Apply(string monitorId, string imagePath)
    {
        _backend.SetWallpaper(monitorId == AllMonitors ? null : monitorId, imagePath);
        Library.AddToHistory(new HistoryEntry(imagePath, monitorId, _time.GetUtcNow()));
        return new WallpaperAssignment(monitorId, PathComparer.Normalize(imagePath));
    }
}

/// <summary>The file exists but is not an image Windows can draw as wallpaper (for example a HEIC photo named .jpg).</summary>
public sealed class UnusableImageException : Exception
{
    public UnusableImageException(string path)
        : base($"Not an image Windows can show as wallpaper: {path}")
    {
        Path = path;
    }

    public string Path { get; }
}
