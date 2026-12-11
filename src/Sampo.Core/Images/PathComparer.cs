namespace Sampo.Core.Images;

/// <summary>Compares file paths the way Windows does: full paths, case-insensitive, either slash.</summary>
public sealed class PathComparer : IEqualityComparer<string>, IComparer<string>
{
    public static readonly PathComparer Instance = new();

    public static string Normalize(string path)
    {
        var full = Path.GetFullPath(path);
        if (Path.DirectorySeparatorChar != Path.AltDirectorySeparatorChar)
        {
            full = full.Replace(Path.AltDirectorySeparatorChar, Path.DirectorySeparatorChar);
        }

        return Path.TrimEndingDirectorySeparator(full);
    }

    /// <summary>True when <paramref name="path"/> is <paramref name="folder"/> or lies inside it.</summary>
    public static bool IsUnder(string path, string folder)
    {
        var p = Normalize(path);
        var f = Normalize(folder);
        if (p.Length == f.Length)
        {
            return string.Equals(p, f, StringComparison.OrdinalIgnoreCase);
        }

        return p.Length > f.Length
            && p.StartsWith(f, StringComparison.OrdinalIgnoreCase)
            && (p[f.Length] == Path.DirectorySeparatorChar || f.EndsWith(Path.DirectorySeparatorChar));
    }

    public bool Equals(string? x, string? y) => string.Equals(x, y, StringComparison.OrdinalIgnoreCase);

    public int GetHashCode(string obj) => StringComparer.OrdinalIgnoreCase.GetHashCode(obj);

    public int Compare(string? x, string? y) => StringComparer.OrdinalIgnoreCase.Compare(x, y);
}
