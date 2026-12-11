# Sampo

Windows wallpaper rotation: random, per monitor, from your own image folders.

Work in progress. Step 1 is the engine (`src/Sampo.Core`): it scans folders, keeps favorites,
exclusions and history, picks images at random and applies them per monitor through the
Windows `IDesktopWallpaper` API. Step 2 is the scheduler, which decides when the wallpaper
changes. The window and the tray icon come next.

## Build and test

Needs the [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0).

```
dotnet build
dotnet test
```

The engine and its tests build on any OS; only applying a wallpaper needs Windows.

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
