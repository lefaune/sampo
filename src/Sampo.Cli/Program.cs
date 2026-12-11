// Small command line tool to try the engine on Windows before the app exists.
using Sampo.Core.Display;
using Sampo.Core.Display.Windows;
using Sampo.Core.Engine;
using Sampo.Core.Images;
using Sampo.Core.Library;
using Sampo.Core.Persistence;
using Sampo.Core.Scheduling;
using Sampo.Core.Scheduling.Windows;
using Sampo.Core.Settings;

const string Usage = """
    sampo add <folder> [--no-subfolders]   add a source folder
    sampo remove <folder>                  remove a source folder
    sampo list                             show sources, image count, favorites, exclusions
    sampo monitors                         list connected monitors
    sampo next [--different|--same|--span] [--fit center|tile|stretch|fit|fill]
                                           put new random wallpapers (default: the saved display setting)
    sampo next-on <monitor index>          change one monitor only
    sampo show <image> [monitor index]     put a chosen image
    sampo fav <image> | unfav <image>      mark or unmark a favorite
    sampo exclude <file or folder> | include <file or folder>
    sampo history [count]                  last wallpapers shown

    sampo run                              change wallpapers on schedule until Ctrl+C
    sampo config                           show the rotation settings
    sampo config mode interval|random|on-demand
    sampo config interval <duration>       e.g. 90s, 15m, 1h30m, 1d
    sampo config random <min> <max>        random delay between two durations
    sampo config display different|same|span
                                           one image per monitor, the same image on all, or one stretched across
    sampo config fit center|tile|stretch|fit|fill
    sampo config logon|unlock|display-change|resume on|off
    sampo config times <HH:mm,HH:mm,...>|none
    sampo config restart-timer on|off      whether a change by hand or event restarts the timer
    sampo pause | resume
    """;

if (args.Length == 0)
{
    Console.WriteLine(Usage);
    return 0;
}

var store = new LibraryStore(Environment.GetEnvironmentVariable("SAMPO_LIBRARY") ?? LibraryStore.DefaultPath);
var settingsStore = new SettingsStore(Environment.GetEnvironmentVariable("SAMPO_SETTINGS") ?? SettingsStore.DefaultPath);
var library = new WallpaperLibrary();
SampoSettings settings;
try
{
    store.Load(library);
    settings = settingsStore.Load();
}
catch (InvalidDataException ex)
{
    Console.Error.WriteLine(ex.Message);
    return 1;
}

try
{
    switch (args[0])
    {
        case "add":
            library.AddSource(new ImageSource(Arg(1), !args.Contains("--no-subfolders")));
            break;
        case "remove":
            library.RemoveSource(Arg(1));
            break;
        case "list":
            library.Refresh();
            foreach (var s in library.Sources)
            {
                Console.WriteLine($"source   {s.Path}{(s.IncludeSubfolders ? "" : "  (no subfolders)")}");
            }

            Console.WriteLine($"images   {library.AllImages.Count} found, {library.GetCandidates().Count} usable");
            foreach (var f in library.Favorites)
            {
                Console.WriteLine($"favorite {f}");
            }

            foreach (var e in library.ExcludedFolders.Concat(library.ExcludedFiles))
            {
                Console.WriteLine($"excluded {e}");
            }

            break;
        case "fav":
            library.SetFavorite(Arg(1), true);
            break;
        case "unfav":
            library.SetFavorite(Arg(1), false);
            break;
        case "exclude":
        case "include":
            var excluded = args[0] == "exclude";
            if (Directory.Exists(Arg(1)))
            {
                library.SetFolderExcluded(Arg(1), excluded);
            }
            else
            {
                library.SetFileExcluded(Arg(1), excluded);
            }

            break;
        case "history":
            var count = args.Length > 1 ? int.Parse(args[1]) : 20;
            foreach (var h in library.History.TakeLast(count))
            {
                Console.WriteLine($"{h.ShownAt.ToLocalTime():yyyy-MM-dd HH:mm}  {h.MonitorId}  {h.ImagePath}");
            }

            break;
        case "config":
            if (args.Length > 1)
            {
                Configure(settings, args.Skip(1).ToArray());
                settingsStore.Save(settings);
            }

            PrintSettings(settings);
            return 0;
        case "pause" or "resume":
            settings.Rotation.Paused = args[0] == "pause";
            settingsStore.Save(settings);
            Console.WriteLine(settings.Rotation.Paused ? "Paused." : "Resumed.");
            return 0;
        case "monitors" or "next" or "next-on" or "show" or "run":
            if (!OperatingSystem.IsWindows())
            {
                Console.Error.WriteLine("Changing wallpapers needs Windows.");
                return 2;
            }

            RunOnWindows();
            break;
        default:
            Console.WriteLine(Usage);
            return 1;
    }
}
catch (Exception ex) when (ex is IOException or ArgumentException or FormatException or UnauthorizedAccessException or InvalidOperationException)
{
    Console.Error.WriteLine(ex.Message);
    return 1;
}

store.Save(library);
return 0;

string Arg(int index) => args.Length > index ? args[index] : throw new ArgumentException(Usage);

[System.Runtime.Versioning.SupportedOSPlatform("windows")]
void RunOnWindows()
{
    using var backend = new DesktopWallpaperBackend();
    var monitors = backend.GetMonitors();
    var options = settings.ToEngineOptions();
    if (args.Contains("--span"))
    {
        options.Mode = MultiMonitorMode.Span;
    }
    else if (args.Contains("--same"))
    {
        options.Mode = MultiMonitorMode.SameOnAll;
    }
    else if (args.Contains("--different"))
    {
        options.Mode = MultiMonitorMode.DifferentPerMonitor;
    }

    var fitIndex = Array.IndexOf(args, "--fit");
    if (fitIndex >= 0)
    {
        options.Fit = Enum.Parse<WallpaperFit>(Arg(fitIndex + 1), ignoreCase: true);
    }

    var engine = new WallpaperEngine(backend, library, options: options);
    string MonitorAt(int argIndex) => monitors[int.Parse(Arg(argIndex))].Id;

    switch (args[0])
    {
        case "monitors":
            foreach (var m in monitors)
            {
                var b = m.Bounds;
                Console.WriteLine($"{m.Index}  {b.Width}x{b.Height} at ({b.Left},{b.Top})  {backend.GetWallpaper(m.Id)}");
            }

            return;
        case "next":
            library.Refresh();
            Print(engine.Next());
            return;
        case "next-on":
            library.Refresh();
            Print(new[] { engine.NextOn(MonitorAt(1)) }.OfType<WallpaperAssignment>().ToList());
            return;
        case "show":
            Print(new[] { engine.Show(Arg(1), args.Length > 2 ? MonitorAt(2) : null) });
            return;
        case "run":
            Run(engine);
            return;
    }
}

[System.Runtime.Versioning.SupportedOSPlatform("windows")]
void Run(WallpaperEngine engine)
{
    var lastScan = DateTimeOffset.MinValue;
    var current = settings;
    using var events = new WindowsSystemEventSource();
    using var scheduler = new RotationScheduler(
        reason =>
        {
            // Read the display settings at each change, so that "sampo config display ..." applies while running.
            engine.Options.Mode = current.Display.Mode;
            engine.Options.Fit = current.Display.Fit;
            if (DateTimeOffset.UtcNow - lastScan > TimeSpan.FromMinutes(10))
            {
                library.Refresh();
                lastScan = DateTimeOffset.UtcNow;
            }

            var result = engine.Next();
            store.Save(library);
            Console.WriteLine($"{DateTime.Now:HH:mm:ss}  {reason}");
            Print(result);
        },
        settings,
        events: events);

    scheduler.RotationFailed += (_, e) => Console.Error.WriteLine($"{DateTime.Now:HH:mm:ss}  {e.Reason} failed: {e.Error.Message}");
    scheduler.ScheduleChanged += (_, _) =>
    {
        var next = scheduler.NextChangeAt;
        Console.WriteLine(scheduler.IsPaused ? "Paused." : next is null ? "Next change: on demand or on an event." : $"Next change: {next.Value.ToLocalTime():HH:mm:ss}");
    };

    // Pick up settings changed by another "sampo config" while running.
    using var watcher = new FileSystemWatcher(Path.GetDirectoryName(settingsStore.FilePath)!, Path.GetFileName(settingsStore.FilePath))
    {
        NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.FileName,
    };
    FileSystemEventHandler reload = (_, _) =>
    {
        try
        {
            current = settingsStore.Load();
            scheduler.UpdateSettings(current);
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException)
        {
            // The file is being written; the next change event will bring it.
        }
    };
    watcher.Changed += reload;
    watcher.Renamed += (s, e) => reload(s, e);
    watcher.EnableRaisingEvents = true;

    using var quit = new ManualResetEventSlim();
    Console.CancelKeyPress += (_, e) =>
    {
        e.Cancel = true;
        quit.Set();
    };

    Console.WriteLine("Running. Press Enter to change now, Ctrl+C to quit.");
    scheduler.Start();
    var input = new Thread(() =>
    {
        while (Console.ReadLine() is not null)
        {
            scheduler.RotateNow();
        }
    }) { IsBackground = true };
    input.Start();
    quit.Wait();
}

void Configure(SampoSettings s, string[] a)
{
    string Value(int i) => a.Length > i ? a[i] : throw new ArgumentException(Usage);
    bool OnOff(int i) => Value(i).ToLowerInvariant() switch
    {
        "on" or "yes" or "true" => true,
        "off" or "no" or "false" => false,
        _ => throw new ArgumentException($"Expected on or off, got \"{Value(i)}\"."),
    };

    switch (a[0].ToLowerInvariant())
    {
        case "mode":
            s.Rotation.Mode = Value(1).ToLowerInvariant() switch
            {
                "interval" => RotationMode.Interval,
                "random" => RotationMode.Random,
                "on-demand" or "ondemand" or "manual" => RotationMode.OnDemand,
                _ => throw new ArgumentException("Mode is interval, random or on-demand."),
            };
            break;
        case "interval":
            s.Rotation.Interval = DurationText.Parse(Value(1));
            s.Rotation.Mode = RotationMode.Interval;
            break;
        case "random":
            s.Rotation.RandomMin = DurationText.Parse(Value(1));
            s.Rotation.RandomMax = DurationText.Parse(Value(2));
            s.Rotation.Mode = RotationMode.Random;
            break;
        case "display":
            s.Display.Mode = Value(1).ToLowerInvariant() switch
            {
                "different" => MultiMonitorMode.DifferentPerMonitor,
                "same" => MultiMonitorMode.SameOnAll,
                "span" => MultiMonitorMode.Span,
                _ => throw new ArgumentException("Display is different, same or span."),
            };
            break;
        case "fit":
            s.Display.Fit = Enum.Parse<WallpaperFit>(Value(1), ignoreCase: true);
            break;
        case "logon":
            s.Triggers.OnLogon = OnOff(1);
            break;
        case "unlock":
            s.Triggers.OnUnlock = OnOff(1);
            break;
        case "display-change":
            s.Triggers.OnDisplayChange = OnOff(1);
            break;
        case "resume":
            s.Triggers.OnResume = OnOff(1);
            break;
        case "restart-timer":
            s.Rotation.RestartTimerAfterChange = OnOff(1);
            break;
        case "times":
            s.Triggers.TimesOfDay = Value(1).Equals("none", StringComparison.OrdinalIgnoreCase)
                ? new List<TimeOnly>()
                : Value(1).Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Select(DurationText.ParseTimeOfDay).ToList();
            break;
        default:
            throw new ArgumentException(Usage);
    }

    s.Normalize();
}

static void PrintSettings(SampoSettings s)
{
    var r = s.Rotation;
    var t = s.Triggers;
    Console.WriteLine(r.Mode switch
    {
        RotationMode.Interval => $"rotation      every {DurationText.Format(r.Interval)}",
        RotationMode.Random => $"rotation      random, between {DurationText.Format(r.RandomMin)} and {DurationText.Format(r.RandomMax)}",
        _ => "rotation      on demand only",
    });
    Console.WriteLine($"paused        {(r.Paused ? "yes" : "no")}");
    Console.WriteLine($"restart timer {(r.RestartTimerAfterChange ? "after any change" : "no")}");
    Console.WriteLine($"display       {s.Display.Mode switch { MultiMonitorMode.SameOnAll => "same image on all monitors", MultiMonitorMode.Span => "one image across monitors", _ => "a different image per monitor" }}, fit {s.Display.Fit.ToString().ToLowerInvariant()}");
    Console.WriteLine($"on logon      {(t.OnLogon ? "on" : "off")}");
    Console.WriteLine($"on unlock     {(t.OnUnlock ? "on" : "off")}");
    Console.WriteLine($"on display    {(t.OnDisplayChange ? "on" : "off")}");
    Console.WriteLine($"on resume     {(t.OnResume ? "on" : "off")}");
    Console.WriteLine($"times of day  {(t.TimesOfDay.Count == 0 ? "none" : string.Join(", ", t.TimesOfDay.Select(x => x.ToString("HH:mm", System.Globalization.CultureInfo.InvariantCulture))))}");
}

static void Print(IReadOnlyList<WallpaperAssignment> result)
{
    if (result.Count == 0)
    {
        Console.WriteLine("No usable image. Add a folder with: sampo add <folder>");
    }

    foreach (var r in result)
    {
        Console.WriteLine($"{r.MonitorId}  {r.ImagePath}");
    }
}
