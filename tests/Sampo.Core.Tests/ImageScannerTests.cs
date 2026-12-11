using Sampo.Core.Images;

namespace Sampo.Core.Tests;

public class ImageScannerTests
{
    [Fact]
    public void Finds_supported_images_in_subfolders()
    {
        using var dir = new TempDir();
        var a = dir.Touch("a.jpg");
        var b = dir.Touch("sub", "b.PNG");
        var c = dir.Touch("sub", "deeper", "c.webp");
        dir.Touch("notes.txt");
        dir.Touch("sub", "clip.mp4");

        var found = ImageScanner.Scan(new[] { new ImageSource(dir.Path) });

        Assert.Equal(new[] { a, b, c }.Select(PathComparer.Normalize).Order(PathComparer.Instance), found);
    }

    [Fact]
    public void Stays_in_the_folder_when_subfolders_are_off()
    {
        using var dir = new TempDir();
        var a = dir.Touch("a.jpg");
        dir.Touch("sub", "b.jpg");

        var found = ImageScanner.Scan(new[] { new ImageSource(dir.Path, IncludeSubfolders: false) });

        Assert.Equal(new[] { PathComparer.Normalize(a) }, found);
    }

    [Fact]
    public void Skips_missing_folders_and_merges_overlapping_sources()
    {
        using var dir = new TempDir();
        dir.Touch("sub", "b.jpg");

        var found = ImageScanner.Scan(new[]
        {
            new ImageSource(Path.Combine(dir.Path, "does-not-exist")),
            new ImageSource(dir.Path),
            new ImageSource(Path.Combine(dir.Path, "sub")),
        });

        Assert.Single(found);
    }

    [Fact]
    public void Honors_cancellation()
    {
        using var dir = new TempDir();
        dir.Touch("a.jpg");
        using var cts = new CancellationTokenSource();
        cts.Cancel();
        Assert.Throws<OperationCanceledException>(() => ImageScanner.Scan(new[] { new ImageSource(dir.Path) }, cts.Token));
    }
}
