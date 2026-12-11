# Sampo

Windows wallpaper rotation: random, per monitor, from your own image folders.

Work in progress. Step 1 is the engine (`src/Sampo.Core`): it scans folders, keeps favorites,
exclusions and history, picks images at random and applies them per monitor through the
Windows `IDesktopWallpaper` API. Step 2 is the scheduler, which decides when the wallpaper
changes. Step 3 is the app: a WinUI 3 window and an icon in the notification area. The
installer comes next.

## The app

`src/Sampo.Desktop` is the Windows app, in French, English and German.

- **Gallery**: thumbnails of every image, with search, a filter (all, favorites, excluded,
  recent) and a folder filter. Each image has a star (favorite) and an eye (exclude); its
  right-click menu shows it now on every monitor or on one, or opens it in File Explorer.
  A double click shows it on every monitor.
- **Folders**: add or remove image folders, with or without subfolders, and folders to exclude.
- **Monitors**: a map of the monitors with their wallpapers; per monitor, whether it changes
  and which folders it takes images from.
- **Rotation**: interval, random delay or on demand, pause, events, times of day, and how
  several monitors share images (a different image each, the same image on all, or one image
  across all), with the fit.
- **Settings**: language, start with Windows, the settings folder.

Closing the window keeps Sampo running in the notification area. Its icon's menu has *Next
wallpaper*, *Pause* / *Resume*, *Open Sampo* and *Quit*; a left click opens the window.
Starting Sampo a second time shows the window of the one already running. With *Start with
Windows* on, Sampo starts at sign-in with `--tray`, straight to the notification area.

```
dotnet run --project src/Sampo.Desktop -p:Platform=x64
```

Each pull request also builds a ready-to-run copy (`Sampo-win-x64`, in the run's artifacts).

The window and the tray icon read and write the same `library.json` and `settings.json` as the
command line; do not run `sampo run` while the app runs, or both will change the wallpaper.

## Build and test

Needs the [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0).

```
dotnet build              # on Windows: everything, the app included
dotnet test
dotnet test Sampo.Portable.slnf   # on Linux or macOS: all but the WinUI app
```

| Project | What | Builds on |
| --- | --- | --- |
| `Sampo.Core` | engine, scheduler, settings | any OS |
| `Sampo.Presentation` | view-models of the window and the tray menu, texts in FR/EN/DE | any OS |
| `Sampo.Windows` | tray icon, start with Windows, single instance (Win32) | any OS, runs on Windows |
| `Sampo.Desktop` | WinUI 3 window | Windows |
| `Sampo.Cli` | command line | any OS |

The logic behind the window is tested on any OS; only applying a wallpaper and the window need Windows.

## Try it on Windows

```
dotnet run --project src/Sampo.Cli -- add "C:\Users\me\Pictures\Wallpapers"
dotnet run --project src/Sampo.Cli -- monitors
dotnet run --project src/Sampo.Cli -- next
dotnet run --project src/Sampo.Cli -- next --span
```

Run it with no argument for every command. Folders, favorites and history live in
`%LOCALAPPDATA%\Sampo\library.json`, rotation settings in `%LOCALAPPDATA%\Sampo\settings.json`.

## When the wallpaper changes

```
dotnet run --project src/Sampo.Cli -- config interval 15m        # every 15 minutes
dotnet run --project src/Sampo.Cli -- config random 10m 2h       # after a random delay
dotnet run --project src/Sampo.Cli -- config mode on-demand      # no timer
dotnet run --project src/Sampo.Cli -- config display same        # same random image on every monitor
dotnet run --project src/Sampo.Cli -- config unlock on
dotnet run --project src/Sampo.Cli -- config times 07:30,19:00
dotnet run --project src/Sampo.Cli -- run                        # Enter changes now, Ctrl+C quits
```

- **Interval**: a fixed delay, from 10 seconds to 7 days.
- **Random**: a new random delay between a minimum and a maximum after each change.
- **On demand**: no timer; changes come from the hotkey and the tray icon (step 3), the command
  line, and the events below.
- **Events**: logon (Sampo starting with the session counts), unlock, a monitor plugged, unplugged
  or resized, waking from sleep, and chosen times of day. Events wait 3 seconds, so a burst gives
  one change once the monitor layout has settled.
- **Display**: a different image per monitor, the same image on all of them, or one image
  stretched across them.
- **Per monitor**: a monitor can be left out of the rotation (it keeps its image), and can take
  its images from chosen folders only (when each monitor has its own image). A monitor whose
  folders have no usable image takes one from any folder.
- A change by hand or by an event starts the timer again, unless `config restart-timer off`.
- Pause stops the timer and the events; a change on demand still works.
- A change due while the computer slept happens when it wakes.

`sampo run` reloads `settings.json` when it changes, so `sampo config ...` and `sampo pause`
apply while it runs.

## How images are picked

- Each monitor gets a different image in a round, unless there are fewer images than monitors.
- The 50 most recently shown images are held back (fewer when the collection is small), so the
  whole folder goes by before anything repeats.
- Favorites come up three times as often as other images.
- Excluded files and folders are never picked; files deleted since the last scan are skipped.

## License

[WTFPL](LICENSE).
