# Sampo

Windows wallpaper rotation: random, per monitor, from your own image folders.

Work in progress. Step 1 is the engine (`src/Sampo.Core`): it scans folders, keeps favorites,
exclusions and history, picks images at random and applies them per monitor through the
Windows `IDesktopWallpaper` API. The scheduler, the window and the tray icon come next.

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

Run it with no argument for every command. Settings live in `%LOCALAPPDATA%\Sampo\library.json`.

## How images are picked

- Each monitor gets a different image in a round, unless there are fewer images than monitors.
- The 50 most recently shown images are held back (fewer when the collection is small), so the
  whole folder goes by before anything repeats.
- Favorites come up three times as often as other images.
- Excluded files and folders are never picked; files deleted since the last scan are skipped.

## License

[WTFPL](LICENSE).
