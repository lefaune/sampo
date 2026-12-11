using Sampo.Core.Images;
using Sampo.Core.Library;
using Sampo.Core.Persistence;
using static Sampo.Core.Tests.TestPaths;

namespace Sampo.Core.Tests;

public class LibraryStoreTests
{
    [Fact]
    public void Saves_and_loads_everything()
    {
        using var dir = new TempDir();
        var store = new LibraryStore(Path.Combine(dir.Path, "nested", "library.json"));
        var lib = new WallpaperLibrary();
        lib.AddSource(new ImageSource(P("pics"), IncludeSubfolders: false));
        lib.SetFavorite(P("pics", "a.jpg"), true);
        lib.SetFileExcluded(P("pics", "b.jpg"), true);
        lib.SetFolderExcluded(P("pics", "private"), true);
        lib.AddToHistory(new HistoryEntry(P("pics", "a.jpg"), "monitor-1", new DateTimeOffset(2026, 12, 11, 20, 0, 0, TimeSpan.Zero)));

        store.Save(lib);
        var loaded = new WallpaperLibrary();
        Assert.True(store.Load(loaded));

        Assert.Equal(lib.Sources, loaded.Sources);
        Assert.Equal(lib.Favorites, loaded.Favorites);
        Assert.Equal(lib.ExcludedFiles, loaded.ExcludedFiles);
        Assert.Equal(lib.ExcludedFolders, loaded.ExcludedFolders);
        Assert.Equal(lib.History, loaded.History);
        Assert.False(File.Exists(store.FilePath + ".tmp"));
    }

    [Fact]
    public void Load_returns_false_without_a_file()
    {
        using var dir = new TempDir();
        Assert.False(new LibraryStore(Path.Combine(dir.Path, "none.json")).Load(new WallpaperLibrary()));
    }

    [Fact]
    public void Load_reports_a_corrupt_file()
    {
        using var dir = new TempDir();
        var file = Path.Combine(dir.Path, "library.json");
        File.WriteAllText(file, "{ not json");
        Assert.Throws<InvalidDataException>(() => new LibraryStore(file).Load(new WallpaperLibrary()));
    }
}
