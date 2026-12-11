namespace Sampo.Core.Images;

/// <summary>A folder the user added as a wallpaper source.</summary>
/// <param name="Path">Absolute folder path.</param>
/// <param name="IncludeSubfolders">Whether to scan subfolders too.</param>
public sealed record ImageSource(string Path, bool IncludeSubfolders = true);

/// <summary>Finds image files usable as wallpapers in the configured folders.</summary>
public static class ImageScanner
{
    /// <summary>Extensions Windows can set as a desktop wallpaper (WebP needs its codec, present on Windows 10 1809+).</summary>
    public static readonly IReadOnlySet<string> SupportedExtensions = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        ".jpg", ".jpeg", ".jfif", ".png", ".bmp", ".gif", ".tif", ".tiff", ".webp",
    };

    public static bool IsSupported(string path) => SupportedExtensions.Contains(System.IO.Path.GetExtension(path));

    /// <summary>
    /// Scans every source and returns the distinct full paths of supported images, sorted.
    /// Missing folders and inaccessible subfolders are skipped silently; hidden and system files are ignored.
    /// </summary>
    public static IReadOnlyList<string> Scan(IEnumerable<ImageSource> sources, CancellationToken cancellationToken = default)
    {
        var found = new HashSet<string>(PathComparer.Instance);
        foreach (var source in sources)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!Directory.Exists(source.Path))
            {
                continue;
            }

            var options = new EnumerationOptions
            {
                RecurseSubdirectories = source.IncludeSubfolders,
                IgnoreInaccessible = true,
                AttributesToSkip = FileAttributes.Hidden | FileAttributes.System,
                ReturnSpecialDirectories = false,
            };

            foreach (var file in Directory.EnumerateFiles(source.Path, "*", options))
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (IsSupported(file))
                {
                    found.Add(PathComparer.Normalize(file));
                }
            }
        }

        var result = found.ToList();
        result.Sort(PathComparer.Instance);
        return result;
    }
}
