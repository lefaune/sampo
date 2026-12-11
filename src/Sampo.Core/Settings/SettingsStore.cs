using System.Text.Json;
using System.Text.Json.Serialization;

namespace Sampo.Core.Settings;

/// <summary>Saves the settings to a JSON file, by default %LOCALAPPDATA%\Sampo\settings.json.</summary>
public sealed class SettingsStore
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase), new TimeOfDayConverter() },
    };

    public SettingsStore(string filePath)
    {
        FilePath = Path.GetFullPath(filePath);
    }

    public string FilePath { get; }

    public static string DefaultPath =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Sampo", "settings.json");

    /// <summary>Reads the file, or returns the defaults when there is none yet. Values out of range are corrected.</summary>
    /// <exception cref="InvalidDataException">The file exists but cannot be read as settings.</exception>
    public SampoSettings Load()
    {
        if (!File.Exists(FilePath))
        {
            return new SampoSettings();
        }

        try
        {
            using var stream = File.OpenRead(FilePath);
            return (JsonSerializer.Deserialize<SampoSettings>(stream, JsonOptions) ?? new SampoSettings()).Normalize();
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException($"Cannot read {FilePath}: {ex.Message}", ex);
        }
    }

    /// <summary>Writes atomically: a temporary file, then a rename over the old one.</summary>
    public void Save(SampoSettings settings)
    {
        settings.Normalize();
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        var temp = FilePath + ".tmp";
        using (var stream = File.Create(temp))
        {
            JsonSerializer.Serialize(stream, settings, JsonOptions);
        }

        File.Move(temp, FilePath, overwrite: true);
    }

    /// <summary>Times of day as "07:30", easier to edit by hand than "07:30:00".</summary>
    private sealed class TimeOfDayConverter : JsonConverter<TimeOnly>
    {
        public override TimeOnly Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            var text = reader.GetString();
            return DurationText.TryParseTimeOfDay(text, out var time)
                ? time
                : throw new JsonException($"\"{text}\" is not a time of day (expected HH:mm).");
        }

        public override void Write(Utf8JsonWriter writer, TimeOnly value, JsonSerializerOptions options) =>
            writer.WriteStringValue(value.ToString("HH:mm", System.Globalization.CultureInfo.InvariantCulture));
    }
}
