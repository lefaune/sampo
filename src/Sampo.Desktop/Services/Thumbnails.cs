using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Windows.Storage;
using Windows.Storage.FileProperties;

namespace Sampo.Desktop.Services;

/// <summary>Helpers called from x:Bind.</summary>
public static class Ui
{
    private static readonly SemaphoreSlim ThumbnailGate = new(4, 4);

    /// <summary>Small pictures for the gallery, decoded at the size they are shown, off the UI thread.</summary>
    public static ImageSource? Thumbnail(string? path) => CreateBitmap(path, 360);

    /// <summary>A bigger picture, for the monitor cards.</summary>
    public static ImageSource? Preview(string? path) => CreateBitmap(path, 640);

    public static Visibility Visible(bool value) => value ? Visibility.Visible : Visibility.Collapsed;

    public static Visibility Collapsed(bool value) => value ? Visibility.Collapsed : Visibility.Visible;

    public static bool Not(bool value) => !value;

    private static ImageSource? CreateBitmap(string? path, uint size)
    {
        if (string.IsNullOrEmpty(path))
        {
            return null;
        }

        var bitmap = new BitmapImage { DecodePixelWidth = (int)size, DecodePixelType = DecodePixelType.Logical };
        var dispatcher = DispatcherQueue.GetForCurrentThread() ?? bitmap.DispatcherQueue;
        if (dispatcher is not null)
        {
            // Keep x:Bind / GridView layout free of WinRT COM calls: GetFileFromPathAsync pumps messages inside XAML's
            // reentrancy-protected layout pass and triggers a 0xC000027B fail-fast in Microsoft.UI.Xaml.dll.
            _ = Task.Run(() => FetchAndApplyAsync(bitmap, dispatcher, path, size));
        }

        return bitmap;
    }

    /// <summary>
    /// First the thumbnail Windows Explorer shows (cached, works for files OneDrive keeps online only and for any format
    /// with a codec installed), then decoding the file itself. A failure leaves the tile empty and goes to sampo.log.
    /// </summary>
    private static async Task FetchAndApplyAsync(BitmapImage bitmap, DispatcherQueue dispatcher, string path, uint size)
    {
        FileStream? fallbackFile = null;
        try
        {
            byte[]? shellBytes = null;
            Exception? shellError = null;
            Exception? fileError = null;

            await ThumbnailGate.WaitAsync().ConfigureAwait(false);
            try
            {
                try
                {
                    var file = await StorageFile.GetFileFromPathAsync(path);
                    using var thumbnail = await file.GetThumbnailAsync(ThumbnailMode.SingleItem, size, ThumbnailOptions.ResizeThumbnail);

                    // Without a picture of the content, the shell answers with the file type's icon: decode the file instead.
                    if (thumbnail is not null && thumbnail.Type == ThumbnailType.Image && thumbnail.Size > 0)
                    {
                        using var input = thumbnail.AsStreamForRead();
                        using var buffer = new MemoryStream(thumbnail.Size <= int.MaxValue ? (int)thumbnail.Size : 0);
                        await input.CopyToAsync(buffer).ConfigureAwait(false);
                        shellBytes = buffer.ToArray();
                    }
                }
                catch (Exception ex)
                {
                    shellError = ex;
                }

                if (shellBytes is null)
                {
                    try
                    {
                        fallbackFile = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 4096, useAsync: true);
                    }
                    catch (Exception ex)
                    {
                        fileError = ex;
                    }
                }
            }
            finally
            {
                ThumbnailGate.Release();
            }

            if (!dispatcher.TryEnqueue(() => _ = ApplyOnUiThreadAsync(bitmap, path, shellBytes, fallbackFile, shellError, fileError)))
            {
                fallbackFile?.Dispose();
            }
        }
        catch (Exception ex)
        {
            fallbackFile?.Dispose();
            App.Log.Write($"No thumbnail for {path}: {Describe(ex)}");
        }
    }

    private static async Task ApplyOnUiThreadAsync(
        BitmapImage bitmap,
        string path,
        byte[]? shellBytes,
        FileStream? fallbackFile,
        Exception? shellError,
        Exception? fileError)
    {
        using var openedFile = fallbackFile;
        if (shellBytes is not null)
        {
            try
            {
                using var memory = new MemoryStream(shellBytes);
                using var stream = memory.AsRandomAccessStream();
                await bitmap.SetSourceAsync(stream);
                return;
            }
            catch (Exception ex)
            {
                shellError = ex;
            }
        }

        if (fileError is not null)
        {
            LogFailure(path, fileError, shellError);
            return;
        }

        try
        {
            using var fallback = openedFile is null
                ? new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 4096, useAsync: true)
                : null;
            var target = openedFile ?? fallback!;
            using var stream = target.AsRandomAccessStream();
            await bitmap.SetSourceAsync(stream);
        }
        catch (Exception ex)
        {
            // Unreadable or not an image after all: the tile stays empty.
            LogFailure(path, ex, shellError);
        }
    }

    private static void LogFailure(string path, Exception ex, Exception? shellError) =>
        App.Log.Write($"No thumbnail for {path}: {Describe(ex)}" + (shellError is null ? string.Empty : $" (shell: {Describe(shellError)})"));

    private static string Describe(Exception ex) => $"{ex.GetType().Name} 0x{ex.HResult:X8} {ex.Message}";
}
