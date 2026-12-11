using Sampo.Core.Images;

namespace Sampo.Core.Selection;

public sealed class PickerOptions
{
    /// <summary>How much more likely a favorite is to be picked than another image. 1 = no preference.</summary>
    public double FavoriteWeight { get; set; } = 3.0;

    /// <summary>
    /// How many of the most recently shown images to hold back. The window shrinks automatically when
    /// the collection is small, so there are always enough fresh images to fill every monitor.
    /// </summary>
    public int AvoidRecentCount { get; set; } = 50;
}

/// <summary>Random choice of wallpapers: no repeats across monitors in one round, recent images held back, favorites weighted.</summary>
public sealed class WallpaperPicker
{
    private readonly Random _random;

    public WallpaperPicker(Random? random = null, PickerOptions? options = null)
    {
        _random = random ?? Random.Shared;
        Options = options ?? new PickerOptions();
    }

    public PickerOptions Options { get; }

    /// <summary>Picks <paramref name="count"/> images.</summary>
    /// <param name="candidates">Images allowed (exclusions already removed).</param>
    /// <param name="count">How many to return, usually one per monitor.</param>
    /// <param name="isFavorite">Tells whether an image is a favorite.</param>
    /// <param name="recentNewestFirst">Recently shown images, newest first.</param>
    /// <returns>
    /// <paramref name="count"/> images, all different when there are enough candidates; repeats only when the
    /// collection has fewer images than <paramref name="count"/>. Empty when there are no candidates.
    /// </returns>
    public IReadOnlyList<string> Pick(
        IReadOnlyList<string> candidates,
        int count,
        Func<string, bool> isFavorite,
        IReadOnlyList<string> recentNewestFirst)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(count);
        if (count == 0 || candidates.Count == 0)
        {
            return Array.Empty<string>();
        }

        var distinct = candidates.Distinct(PathComparer.Instance).ToList();
        var window = Math.Clamp(Options.AvoidRecentCount, 0, Math.Max(0, distinct.Count - count));
        var held = new HashSet<string>(recentNewestFirst.Take(window), PathComparer.Instance);

        var pool = distinct.Where(c => !held.Contains(c)).Select(c => (Path: c, Weight: WeightOf(c, isFavorite))).ToList();
        var result = new List<string>(count);
        while (result.Count < count && pool.Count > 0)
        {
            var index = WeightedIndex(pool);
            result.Add(pool[index].Path);
            pool.RemoveAt(index);
        }

        // Fewer images than monitors: reuse, still at random.
        while (result.Count < count)
        {
            result.Add(distinct[_random.Next(distinct.Count)]);
        }

        return result;
    }

    private double WeightOf(string path, Func<string, bool> isFavorite) =>
        isFavorite(path) ? Math.Max(Options.FavoriteWeight, 0.0) : 1.0;

    private int WeightedIndex(List<(string Path, double Weight)> pool)
    {
        var total = 0.0;
        foreach (var item in pool)
        {
            total += item.Weight;
        }

        if (total <= 0)
        {
            return _random.Next(pool.Count);
        }

        var target = _random.NextDouble() * total;
        for (var i = 0; i < pool.Count; i++)
        {
            target -= pool[i].Weight;
            if (target < 0)
            {
                return i;
            }
        }

        return pool.Count - 1;
    }
}
