using Sampo.Core.Images;

namespace Sampo.Core.Library;

/// <summary>What is saved to disk between runs.</summary>
public sealed class LibraryState
{
    public int Version { get; set; } = 1;

    public List<ImageSource> Sources { get; set; } = new();

    public List<string> Favorites { get; set; } = new();

    public List<string> ExcludedFiles { get; set; } = new();

    public List<string> ExcludedFolders { get; set; } = new();

    public List<HistoryEntry> History { get; set; } = new();
}
