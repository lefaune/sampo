using System.Runtime.InteropServices;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;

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
        _ = LoadAsync(bitmap, path);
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
        _ = LoadAsync(bitmap, path);
        return bitmap;
    }

    public static Visibility Visible(bool value) => value ? Visibility.Visible : Visibility.Collapsed;

    public static Visibility Collapsed(bool value) => value ? Visibility.Collapsed : Visibility.Visible;

    public static bool Not(bool value) => !value;

    private static async Task LoadAsync(BitmapImage bitmap, string path)
    {
        try
        {
            using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 4096, useAsync: true);
            using var stream = file.AsRandomAccessStream();
            await bitmap.SetSourceAsync(stream);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or COMException or ArgumentException)
        {
            // Unreadable or not an image after all: the tile stays empty.
        }
    }
}
