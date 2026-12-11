// Small command line tool to try the engine on Windows before the app exists.
using Sampo.Core.Display;
using Sampo.Core.Display.Windows;
using Sampo.Core.Engine;
using Sampo.Core.Images;
using Sampo.Core.Library;
using Sampo.Core.Persistence;

const string Usage = """
    sampo add <folder> [--no-subfolders]   add a source folder
    sampo remove <folder>                  remove a source folder
    sampo list                             show sources, image count, favorites, exclusions
    sampo monitors                         list connected monitors
    sampo next [--same|--span] [--fit center|tile|stretch|fit|fill]
                                           put new random wallpapers
    sampo next-on <monitor index>          change one monitor only
    sampo show <image> [monitor index]     put a chosen image
    sampo fav <image> | unfav <image>      mark or unmark a favorite
    sampo exclude <file or folder> | include <file or folder>
    sampo history [count]                  last wallpapers shown
    """;

if (args.Length == 0)
{
    Console.WriteLine(Usage);
    return 0;
}

var store = new LibraryStore(Environment.GetEnvironmentVariable("SAMPO_LIBRARY") ?? LibraryStore.DefaultPath);
var library = new WallpaperLibrary();
store.Load(library);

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
        case "monitors" or "next" or "next-on" or "show":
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
catch (Exception ex) when (ex is IOException or ArgumentException or FormatException or UnauthorizedAccessException)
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
    var options = new EngineOptions
    {
        Mode = args.Contains("--span") ? MultiMonitorMode.Span
            : args.Contains("--same") ? MultiMonitorMode.SameOnAll
            : MultiMonitorMode.DifferentPerMonitor,
    };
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
    }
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
