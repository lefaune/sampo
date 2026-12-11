using Sampo.Core.Images;
using Sampo.Core.Library;
using static Sampo.Core.Tests.TestPaths;

namespace Sampo.Core.Tests;

public class WallpaperLibraryTests
{
    [Fact]
    public void Excluded_files_and_folders_are_not_candidates()
    {
        var lib = new WallpaperLibrary();
        lib.SetImages(new[] { P("a", "1.jpg"), P("a", "2.jpg"), P("b", "c", "3.jpg"), P("bb", "4.jpg") });
        lib.SetFileExcluded(P("a", "1.jpg"), true);
        lib.SetFolderExcluded(P("b"), true);

        Assert.Equal(new[] { P("a", "2.jpg"), P("bb", "4.jpg") }, lib.GetCandidates());
        Assert.Equal(4, lib.AllImages.Count);
    }

    [Fact]
    public void Exclusions_can_be_undone()
    {
        var lib = new WallpaperLibrary();
        lib.SetImages(new[] { P("a", "1.jpg") });
        lib.SetFolderExcluded(P("a"), true);
        Assert.Empty(lib.GetCandidates());
        lib.SetFolderExcluded(P("a"), false);
        Assert.Single(lib.GetCandidates());
    }

    [Fact]
    public void Paths_compare_without_case()
    {
        var lib = new WallpaperLibrary();
        lib.SetFavorite(P("Pics", "Sea.JPG"), true);
        Assert.True(lib.IsFavorite(P("pics", "sea.jpg")));
    }

    [Fact]
    public void Excluding_a_favorite_removes_it_from_favorites()
    {
        var lib = new WallpaperLibrary();
        lib.SetFavorite(P("x.jpg"), true);
        lib.SetFileExcluded(P("x.jpg"), true);
        Assert.False(lib.IsFavorite(P("x.jpg")));
    }

    [Fact]
    public void History_keeps_only_the_newest_entries()
    {
        var lib = new WallpaperLibrary(historyCapacity: 3);
        for (var i = 0; i < 5; i++)
        {
            lib.AddToHistory(new HistoryEntry(P($"{i}.jpg"), "m", DateTimeOffset.UnixEpoch.AddMinutes(i)));
        }

        Assert.Equal(new[] { P("2.jpg"), P("3.jpg"), P("4.jpg") }, lib.History.Select(h => h.ImagePath));
    }

    [Fact]
    public void Recent_images_are_distinct_and_newest_first()
    {
        var lib = new WallpaperLibrary();
        foreach (var name in new[] { "a", "b", "a", "c" })
        {
            lib.AddToHistory(new HistoryEntry(P(name + ".jpg"), "m", DateTimeOffset.UnixEpoch));
        }

        Assert.Equal(new[] { P("c.jpg"), P("a.jpg"), P("b.jpg") }, lib.RecentImages(10));
        Assert.Equal(new[] { P("c.jpg"), P("a.jpg") }, lib.RecentImages(2));
    }

    [Fact]
    public void Previous_is_per_monitor()
    {
        var lib = new WallpaperLibrary();
        lib.AddToHistory(new HistoryEntry(P("1.jpg"), "left", DateTimeOffset.UnixEpoch));
        lib.AddToHistory(new HistoryEntry(P("2.jpg"), "right", DateTimeOffset.UnixEpoch));
        lib.AddToHistory(new HistoryEntry(P("3.jpg"), "left", DateTimeOffset.UnixEpoch));

        Assert.Equal(P("1.jpg"), lib.PreviousOn("left")!.ImagePath);
        Assert.Null(lib.PreviousOn("right"));
    }

    [Fact]
    public void Changes_raise_the_event_only_when_something_changed()
    {
        var lib = new WallpaperLibrary();
        var raised = 0;
        lib.Changed += (_, _) => raised++;
        lib.SetFavorite(P("a.jpg"), true);
        lib.SetFavorite(P("a.jpg"), true);
        lib.SetFavorite(P("b.jpg"), false);
        Assert.Equal(1, raised);
    }

    [Fact]
    public void Adding_a_source_twice_updates_it()
    {
        var lib = new WallpaperLibrary();
        lib.AddSource(new ImageSource(P("pics"), IncludeSubfolders: true));
        lib.AddSource(new ImageSource(P("PICS"), IncludeSubfolders: false));
        var source = Assert.Single(lib.Sources);
        Assert.False(source.IncludeSubfolders);
        Assert.True(lib.RemoveSource(P("pics")));
        Assert.Empty(lib.Sources);
    }

    [Theory]
    [InlineData(new[] { "pics", "a.jpg" }, new[] { "pics" }, true)]
    [InlineData(new[] { "pics", "sub", "a.jpg" }, new[] { "pics" }, true)]
    [InlineData(new[] { "pics2", "a.jpg" }, new[] { "pics" }, false)]
    [InlineData(new[] { "pics" }, new[] { "pics" }, true)]
    public void IsUnder_matches_whole_folder_names(string[] path, string[] folder, bool expected)
    {
        Assert.Equal(expected, PathComparer.IsUnder(P(path), P(folder)));
    }
}
