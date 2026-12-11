using Sampo.Core.Images;
using static Sampo.Presentation.Tests.Harness;

namespace Sampo.Presentation.Tests;

public class FoldersTests
{
    [Fact]
    public async Task Adding_a_folder_scans_it_and_fills_the_gallery()
    {
        using var h = new Harness();
        h.AddFolderOnDisk("new", 7);
        await h.StartAsync();
        h.Picker.Answers.Enqueue(P("new"));

        h.Main.Folders.AddFolderCommand.Execute(null);
        await h.Main.Folders.AddFolderCommand.Completion;

        var folder = Assert.Single(h.Main.Folders.Sources);
        Assert.Equal("new", folder.Name);
        Assert.Equal(7, folder.ImageCount);
        Assert.Equal(7, h.Main.Gallery.Items.Count);
        Assert.False(h.Main.Folders.HasNoSources);
        Assert.Contains("new", File.ReadAllText(h.LibraryPath));
    }

    [Fact]
    public async Task Cancelling_the_picker_changes_nothing()
    {
        using var h = new Harness();
        await h.StartAsync();
        h.Picker.Answers.Enqueue(null);

        h.Main.Folders.AddFolderCommand.Execute(null);
        await h.Main.Folders.AddFolderCommand.Completion;

        Assert.True(h.Main.Folders.HasNoSources);
    }

    [Fact]
    public async Task Subfolders_can_be_left_out()
    {
        using var h = new Harness();
        h.AddFolderOnDisk("top", 2);
        h.AddFolderOnDisk(Path.Combine("top", "sub"), 3);
        await h.StartAsync(l => l.AddSource(new ImageSource(P("top"))));
        var folder = Assert.Single(h.Main.Folders.Sources);
        Assert.Equal(5, folder.ImageCount);

        folder.IncludeSubfolders = false;
        await h.Main.Folders.LastChange;

        Assert.Equal(2, h.Controller.Library.AllImages.Count);
        Assert.False(h.Controller.Library.Sources[0].IncludeSubfolders);
        Assert.Equal(2, h.Main.Folders.Sources[0].ImageCount);
    }

    [Fact]
    public async Task Removing_a_folder_empties_the_gallery()
    {
        using var h = new Harness();
        h.AddFolderOnDisk("pics", 3);
        await h.StartAsync(l => l.AddSource(new ImageSource(P("pics"))));

        h.Main.Folders.Sources[0].RemoveCommand.Execute(null);
        await h.Main.Folders.LastChange;

        Assert.Empty(h.Main.Folders.Sources);
        Assert.Empty(h.Main.Gallery.Items);
    }

    [Fact]
    public async Task A_missing_folder_says_so()
    {
        using var h = new Harness();
        await h.StartAsync(l => l.AddSource(new ImageSource(P("gone"))));

        Assert.Equal(h.Main.Text.FolderMissing, h.Main.Folders.Sources[0].Details);
    }

    [Fact]
    public async Task Excluded_folders_can_be_added_and_taken_back()
    {
        using var h = new Harness();
        h.AddFolderOnDisk("pics", 3);
        await h.StartAsync(l => l.AddSource(new ImageSource(P("pics"))));
        h.Picker.Answers.Enqueue(P("pics"));

        h.Main.Folders.AddExcludedFolderCommand.Execute(null);
        await h.Main.Folders.AddExcludedFolderCommand.Completion;

        Assert.Equal(P("pics"), Assert.Single(h.Main.Folders.ExcludedFolders).Path);
        Assert.Empty(h.Controller.Library.GetCandidates());

        h.Main.Folders.ExcludedFolders[0].IncludeAgainCommand.Execute(null);

        Assert.True(h.Main.Folders.HasNoExcludedFolders);
        Assert.Equal(3, h.Controller.Library.GetCandidates().Count);
    }
}
