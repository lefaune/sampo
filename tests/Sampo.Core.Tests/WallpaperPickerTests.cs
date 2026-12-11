using Sampo.Core.Images;
using Sampo.Core.Selection;
using static Sampo.Core.Tests.TestPaths;

namespace Sampo.Core.Tests;

public class WallpaperPickerTests
{
    private static readonly Func<string, bool> NoFavorites = _ => false;

    private static WallpaperPicker Picker(int seed, double favoriteWeight = 3, int avoidRecent = 50) =>
        new(new Random(seed), new PickerOptions { FavoriteWeight = favoriteWeight, AvoidRecentCount = avoidRecent });

    [Fact]
    public void Returns_nothing_without_candidates()
    {
        Assert.Empty(Picker(1).Pick(Array.Empty<string>(), 3, NoFavorites, Array.Empty<string>()));
    }

    [Fact]
    public void Returns_nothing_when_count_is_zero()
    {
        Assert.Empty(Picker(1).Pick(Gallery(5), 0, NoFavorites, Array.Empty<string>()));
    }

    [Fact]
    public void Rejects_negative_count()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Picker(1).Pick(Gallery(5), -1, NoFavorites, Array.Empty<string>()));
    }

    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(6)]
    public void Gives_each_monitor_a_different_image(int monitors)
    {
        var images = Gallery(monitors + 1);
        for (var seed = 0; seed < 200; seed++)
        {
            var picked = Picker(seed).Pick(images, monitors, NoFavorites, Array.Empty<string>());
            Assert.Equal(monitors, picked.Count);
            Assert.Equal(monitors, picked.Distinct(PathComparer.Instance).Count());
            Assert.All(picked, p => Assert.Contains(p, images));
        }
    }

    [Fact]
    public void Never_picks_recently_shown_images_when_others_remain()
    {
        var images = Gallery(20);
        var recent = images.Take(10).Reverse().ToList();
        for (var seed = 0; seed < 200; seed++)
        {
            var picked = Picker(seed, avoidRecent: 10).Pick(images, 2, NoFavorites, recent);
            Assert.All(picked, p => Assert.DoesNotContain(p, recent));
        }
    }

    [Fact]
    public void Holds_back_only_the_newest_recent_images_when_the_collection_is_small()
    {
        // 3 images, 2 monitors, all 3 shown recently: only the newest can be held back.
        var images = Gallery(3);
        var recent = new List<string> { images[2], images[1], images[0] };
        for (var seed = 0; seed < 200; seed++)
        {
            var picked = Picker(seed).Pick(images, 2, NoFavorites, recent);
            Assert.Equal(new[] { images[0], images[1] }, picked.Order(PathComparer.Instance));
        }
    }

    [Fact]
    public void Repeats_images_only_when_there_are_fewer_images_than_monitors()
    {
        var images = Gallery(2);
        var picked = Picker(7).Pick(images, 5, NoFavorites, Array.Empty<string>());
        Assert.Equal(5, picked.Count);
        Assert.All(picked, p => Assert.Contains(p, images));
        Assert.Equal(2, picked.Distinct().Count());
    }

    [Fact]
    public void Shows_every_image_once_before_any_repeat()
    {
        var images = Gallery(12);
        var picker = Picker(42, avoidRecent: 11);
        var history = new List<string>();
        for (var round = 0; round < images.Count; round++)
        {
            var newestFirst = Enumerable.Reverse(history).ToList();
            history.Add(picker.Pick(images, 1, NoFavorites, newestFirst).Single());
        }

        Assert.Equal(images.Count, history.Distinct().Count());
    }

    [Fact]
    public void Picks_uniformly_without_favorites()
    {
        var images = Gallery(4);
        var counts = Count(Picker(3), images, NoFavorites, 20_000);
        Assert.All(counts.Values, c => Assert.InRange(c / 20_000.0, 0.22, 0.28));
    }

    [Fact]
    public void Picks_favorites_more_often_by_their_weight()
    {
        // One favorite of weight 3 among 4 images: 3 / (3 + 1 + 1 + 1) = 50 %.
        var images = Gallery(4);
        var counts = Count(Picker(5, favoriteWeight: 3), images, p => p == images[0], 20_000);
        Assert.InRange(counts[images[0]] / 20_000.0, 0.47, 0.53);
    }

    [Fact]
    public void Never_picks_favorites_with_zero_weight_while_others_remain()
    {
        var images = Gallery(4);
        var counts = Count(Picker(5, favoriteWeight: 0), images, p => p == images[0], 2_000);
        Assert.False(counts.ContainsKey(images[0]));
    }

    [Fact]
    public void Still_picks_when_every_weight_is_zero()
    {
        var images = Gallery(3);
        var picked = Picker(5, favoriteWeight: 0).Pick(images, 3, _ => true, Array.Empty<string>());
        Assert.Equal(3, picked.Distinct().Count());
    }

    [Fact]
    public void Same_seed_gives_same_sequence()
    {
        var images = Gallery(50);
        var a = Picker(99).Pick(images, 3, NoFavorites, Array.Empty<string>());
        var b = Picker(99).Pick(images, 3, NoFavorites, Array.Empty<string>());
        Assert.Equal(a, b);
    }

    [Fact]
    public void Ignores_duplicate_candidates()
    {
        var images = Gallery(2);
        var doubled = images.Concat(images.Select(i => i.ToUpperInvariant())).ToList();
        var picked = Picker(1).Pick(doubled, 2, NoFavorites, Array.Empty<string>());
        Assert.Equal(2, picked.Distinct(PathComparer.Instance).Count());
    }

    private static Dictionary<string, int> Count(WallpaperPicker picker, List<string> images, Func<string, bool> fav, int rounds)
    {
        var counts = new Dictionary<string, int>();
        for (var i = 0; i < rounds; i++)
        {
            var p = picker.Pick(images, 1, fav, Array.Empty<string>()).Single();
            counts[p] = counts.GetValueOrDefault(p) + 1;
        }

        return counts;
    }
}
