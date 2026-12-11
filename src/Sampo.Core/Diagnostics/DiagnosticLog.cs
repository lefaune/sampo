namespace Sampo.Core.Diagnostics;

/// <summary>
/// A small text log (sampo.log next to settings.json) of wallpaper changes and errors, to understand reports such as
/// a black desktop or empty thumbnails. It never grows past <see cref="MaxBytes"/>: the previous part is kept as sampo.old.log.
/// </summary>
public sealed class DiagnosticLog
{
    public const long MaxBytes = 512 * 1024;

    private readonly object _gate = new();
    private readonly TimeProvider _time;

    public DiagnosticLog(string path, TimeProvider? time = null)
    {
        Path = path;
        _time = time ?? TimeProvider.System;
    }

    /// <summary>%LOCALAPPDATA%\Sampo\sampo.log.</summary>
    public static string DefaultPath =>
        System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Sampo", "sampo.log");

    public string Path { get; }

    public string OldPath => System.IO.Path.ChangeExtension(Path, ".old.log");

    /// <summary>Adds one line. Never throws: a log that cannot be written must not stop Sampo.</summary>
    public void Write(string message)
    {
        var line = $"{_time.GetLocalNow():yyyy-MM-dd HH:mm:ss} {message.ReplaceLineEndings(" ")}{Environment.NewLine}";
        lock (_gate)
        {
            try
            {
                Directory.CreateDirectory(System.IO.Path.GetDirectoryName(System.IO.Path.GetFullPath(Path))!);
                var info = new FileInfo(Path);
                if (info.Exists && info.Length + line.Length > MaxBytes)
                {
                    File.Move(Path, OldPath, overwrite: true);
                }

                File.AppendAllText(Path, line);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // Nothing more can be done.
            }
        }
    }
}
