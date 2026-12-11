using System.Text.Json;
using Sampo.Core.Library;

namespace Sampo.Core.Persistence;

/// <summary>Saves the library to a JSON file, by default %LOCALAPPDATA%\Sampo\library.json.</summary>
public sealed class LibraryStore
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    };

    public LibraryStore(string filePath)
    {
        FilePath = Path.GetFullPath(filePath);
    }

    public string FilePath { get; }

    public static string DefaultPath =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Sampo", "library.json");

    /// <summary>Loads the file into <paramref name="library"/>. Returns false if there is no file yet.</summary>
    /// <exception cref="InvalidDataException">The file exists but cannot be read as a library.</exception>
    public bool Load(WallpaperLibrary library)
    {
        if (!File.Exists(FilePath))
        {
            return false;
        }

        LibraryState? state;
        try
        {
            using var stream = File.OpenRead(FilePath);
            state = JsonSerializer.Deserialize<LibraryState>(stream, JsonOptions);
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException($"Cannot read {FilePath}.", ex);
        }

        library.Restore(state ?? new LibraryState());
        return true;
    }

    /// <summary>Writes atomically: a temporary file, then a rename over the old one.</summary>
    public void Save(WallpaperLibrary library)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        var temp = FilePath + ".tmp";
        using (var stream = File.Create(temp))
        {
            JsonSerializer.Serialize(stream, library.Snapshot(), JsonOptions);
        }

        File.Move(temp, FilePath, overwrite: true);
    }
}
