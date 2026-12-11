namespace Sampo.Core.Library;

/// <summary>One wallpaper shown on one monitor.</summary>
public sealed record HistoryEntry(string ImagePath, string MonitorId, DateTimeOffset ShownAt);
