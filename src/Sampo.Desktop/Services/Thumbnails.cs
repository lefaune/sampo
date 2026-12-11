using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Windows.Storage;
using Windows.Storage.FileProperties;

namespace Sampo.Desktop.Services;

/// <summary>Helpers called from x:Bind.</summary>
public static class Ui
{
    /// <summary>Small pictures for the gallery, decoded at the size they are shown, off the UI thread.</summary>
    public static ImageSource? Thumbnail(string? path)
    {
        if (string.IsNullOrEmpty(path))
        {
            return null;
        }

        var bitmap = new BitmapImage { DecodePixelWidth = 360, DecodePixelType = DecodePixelType.Logical };
        _ = LoadAsync(bitmap, path, 360);
        return bitmap;
    }

    /// <summary>A bigger picture, for the monitor cards.</summary>
    public static ImageSource? Preview(string? path)
    {
        if (string.IsNullOrEmpty(path))
        {
            return null;
        }

        var bitmap = new BitmapImage { DecodePixelWidth = 640, DecodePixelType = DecodePixelType.Logical };
        _ = LoadAsync(bitmap, path, 640);
        return bitmap;
    }

    public static Visibility Visible(bool value) => value ? Visibility.Visible : Visibility.Collapsed;

    public static Visibility Collapsed(bool value) => value ? Visibility.Collapsed : Visibility.Visible;

    public static bool Not(bool value) => !value;

    /// <summary>
    /// First the thumbnail Windows Explorer shows (cached, works for files OneDrive keeps online only and for any format
    /// with a codec installed), then decoding the file itself. A failure leaves the tile empty and goes to sampo.log.
    /// </summary>
    private static async Task LoadAsync(BitmapImage bitmap, string path, uint size)
    {
        Exception? shellError = null;
        try
        {
            var file = await StorageFile.GetFileFromPathAsync(path);
            using var thumbnail = await file.GetThumbnailAsync(ThumbnailMode.SingleItem, size, ThumbnailOptions.ResizeThumbnail);

            // Without a picture of the content, the shell answers with the file type's icon: decode the file instead.
            if (thumbnail is not null && thumbnail.Type == ThumbnailType.Image && thumbnail.Size > 0)
            {
                await bitmap.SetSourceAsync(thumbnail);
                return;
            }
        }
        catch (Exception ex)
        {
            shellError = ex;
        }

        try
        {
            using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 4096, useAsync: true);
            using var stream = file.AsRandomAccessStream();
            await bitmap.SetSourceAsync(stream);
        }
        catch (Exception ex)
        {
            // Unreadable or not an image after all: the tile stays empty.
            App.Log.Write($"No thumbnail for {path}: {Describe(ex)}" + (shellError is null ? string.Empty : $" (shell: {Describe(shellError)})"));
        }
    }

    private static string Describe(Exception ex) => $"{ex.GetType().Name} 0x{ex.HResult:X8} {ex.Message}";
}
