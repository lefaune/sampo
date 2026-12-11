using Sampo.Core.Engine;
using Sampo.Core.Images;
using Sampo.Presentation.ViewModels;
using static Sampo.Presentation.Tests.Harness;

namespace Sampo.Presentation.Tests;

public class GalleryTests
{
    private static async Task<Harness> StartWithImages()
    {
        var h = new Harness();
        h.AddFolderOnDisk("cats", 4);
        h.AddFolderOnDisk("dogs", 6);
        return await h.StartAsync(l =>
        {
            l.AddSource(new ImageSource(P("cats")));
            l.AddSource(new ImageSource(P("dogs")));
            l.SetFavorite(P("cats", "cats01.jpg"), true);
            l.SetFileExcluded(P("dogs", "dogs02.jpg"), true);
        });
    }

    [Fact]
    public async Task Lists_every_image_with_its_state()
    {
        using var h = await StartWithImages();
        var g = h.Main.Gallery;

        Assert.Equal(10, g.Items.Count);
        Assert.True(g.Items.Single(i => i.FileName == "cats01.jpg").IsFavorite);
        var excluded = g.Items.Single(i => i.FileName == "dogs02.jpg");
        Assert.True(excluded.IsExcluded);
        Assert.Equal(0.4, excluded.Opacity);
        Assert.Equal(h.Main.Text.Format(h.Main.Text.GallerySummary, 10, 1, 1), g.Summary);
    }

    [Theory]
    [InlineData(GalleryFilter.Favorites, 1)]
    [InlineData(GalleryFilter.Excluded, 1)]
    [InlineData(GalleryFilter.All, 10)]
    public async Task Filters(GalleryFilter filter, int expected)
    {
        using var h = await StartWithImages();

        h.Main.Gallery.Filter = filter;

        Assert.Equal(expected, h.Main.Gallery.Items.Count);
        Assert.Equal((int)filter, h.Main.Gallery.FilterIndex);
    }

    [Fact]
    public async Task Search_and_folder_narrow_the_list()
    {
        using var h = await StartWithImages();
        var g = h.Main.Gallery;

        g.SearchText = "DOGS0";
        Assert.Equal(6, g.Items.Count);

        g.SearchText = string.Empty;
        Assert.Equal(new[] { h.Main.Text.AllFolders, "cats", "dogs" }, g.FolderNames);
        g.FolderIndex = 1;
        Assert.Equal(4, g.Items.Count);

        g.SearchText = "nothing like this";
        Assert.True(g.IsEmpty);
        Assert.Equal(h.Main.Text.GalleryEmpty, g.EmptyText);
    }

    [Fact]
    public async Task Recent_lists_what_was_shown_newest_first()
    {
        using var h = await StartWithImages();
        h.Controller.Show(P("dogs", "dogs03.jpg"));
        h.Controller.Show(P("cats", "cats00.jpg"));

        h.Main.Gallery.Filter = GalleryFilter.Recent;

        Assert.Equal(new[] { "cats00.jpg", "dogs03.jpg" }, h.Main.Gallery.Items.Select(i => i.FileName).Take(2));
    }

    [Fact]
    public async Task Unfavoriting_in_the_favorites_view_takes_the_image_out_and_saves()
    {
        using var h = await StartWithImages();
        var g = h.Main.Gallery;
        g.Filter = GalleryFilter.Favorites;
        var item = Assert.Single(g.Items);

        item.ToggleFavoriteCommand.Execute(null);

        Assert.Empty(g.Items);
        Assert.True(g.IsEmpty);
        Assert.DoesNotContain("cats01", File.ReadAllText(h.LibraryPath).Split("excludedFiles")[0]);
    }

    [Fact]
    public async Task Excluding_a_favorite_drops_the_star_and_labels_follow()
    {
        using var h = await StartWithImages();
        var item = h.Main.Gallery.Items.Single(i => i.FileName == "cats01.jpg");
        Assert.Equal(h.Main.Text.Unfavorite, item.FavoriteLabel);

        item.ToggleExcludedCommand.Execute(null);

        Assert.True(item.IsExcluded);
        Assert.False(item.IsFavorite);
        Assert.Equal(h.Main.Text.Include, item.ExcludeLabel);
        Assert.Equal(h.Main.Text.Favorite, item.FavoriteLabel);
        Assert.True(h.Controller.Library.IsExcluded(item.Path));
    }

    [Fact]
    public async Task Showing_an_image_marks_it_on_screen()
    {
        using var h = await StartWithImages();
        var g = h.Main.Gallery;
        var item = g.Items[3];
        Assert.Equal(2, g.Monitors.Count);

        item.ShowOnMonitorCommand.Execute("m1");

        Assert.Equal(item.Path, h.Backend.Shown["m1"]);
        Assert.True(item.IsOnScreen);
        Assert.Equal(item.Path, h.Main.Monitors.Monitors[1].CurrentImage);

        item.ShowOnAllCommand.Execute(null);
        Assert.All(h.Backend.Shown.Values, v => Assert.Equal(item.Path, v));
    }

    [Fact]
    public async Task No_per_monitor_menu_when_all_monitors_share_one_image()
    {
        using var h = await StartWithImages();

        h.Main.Rotation.DisplayModeIndex = 1;

        Assert.Equal(MultiMonitorMode.SameOnAll, h.Controller.Settings.Display.Mode);
        Assert.Empty(h.Main.Gallery.Monitors);
    }

    [Fact]
    public async Task Reveal_opens_the_shell()
    {
        using var h = await StartWithImages();

        h.Main.Gallery.Items[0].RevealCommand.Execute(null);

        Assert.Equal(h.Main.Gallery.Items[0].Path, Assert.Single(h.Shell.Revealed));
    }

    [Fact]
    public async Task Without_folders_the_empty_text_says_to_add_one()
    {
        using var h = new Harness();
        await h.StartAsync();

        Assert.True(h.Main.Gallery.IsEmpty);
        Assert.Equal(h.Main.Text.GalleryNoFolder, h.Main.Gallery.EmptyText);
    }

    [Fact]
    public async Task Thumbnail_size_stays_in_range()
    {
        using var h = await StartWithImages();

        h.Main.Gallery.ThumbnailSize = 5000;

        Assert.Equal(360, h.Main.Gallery.ThumbnailSize);
    }
}
