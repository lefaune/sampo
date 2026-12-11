using Sampo.Core.Display;
using Windows.Graphics.Imaging;

namespace Sampo.Desktop.Services;

/// <summary>Converts with the Windows Imaging Component: any format Windows reads (16-bit PNG included), photo orientation respected.</summary>
internal sealed class WicJpegConverter : IJpegConverter
{
    private const float Quality = 0.93f;

    public void Convert(string sourcePath, string jpegPath, int coverWidth, int coverHeight) =>
        // Off the UI thread, so the WinRT calls never wait for it.
        Task.Run(() => ConvertAsync(sourcePath, jpegPath, coverWidth, coverHeight)).GetAwaiter().GetResult();

    private static async Task ConvertAsync(string sourcePath, string jpegPath, int coverWidth, int coverHeight)
    {
        using var file = new FileStream(sourcePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 4096, useAsync: true);
        using var input = file.AsRandomAccessStream();
        var decoder = await BitmapDecoder.CreateAsync(input);

        // Shrink to just cover the screen; never enlarge.
        uint width = decoder.OrientedPixelWidth;
        uint height = decoder.OrientedPixelHeight;
        var scale = Math.Min(1.0, Math.Max((double)coverWidth / width, (double)coverHeight / height));
        var transform = new BitmapTransform
        {
            ScaledWidth = Math.Max(1u, (uint)Math.Round(decoder.PixelWidth * scale)),
            ScaledHeight = Math.Max(1u, (uint)Math.Round(decoder.PixelHeight * scale)),
            InterpolationMode = BitmapInterpolationMode.Fant,
        };
        var pixels = await decoder.GetPixelDataAsync(
            BitmapPixelFormat.Bgra8,
            BitmapAlphaMode.Ignore,
            transform,
            ExifOrientationMode.RespectExifOrientation,
            ColorManagementMode.ColorManageToSRgb);
        var outWidth = Math.Max(1u, (uint)Math.Round(width * scale));
        var outHeight = Math.Max(1u, (uint)Math.Round(height * scale));

        using var jpeg = new FileStream(jpegPath, FileMode.Create, FileAccess.ReadWrite, FileShare.None, 4096, useAsync: true);
        using var output = jpeg.AsRandomAccessStream();
        var options = new BitmapPropertySet
        {
            { "ImageQuality", new BitmapTypedValue(Quality, global::Windows.Foundation.PropertyType.Single) },
        };
        var encoder = await BitmapEncoder.CreateAsync(BitmapEncoder.JpegEncoderId, output, options);
        encoder.SetPixelData(BitmapPixelFormat.Bgra8, BitmapAlphaMode.Ignore, outWidth, outHeight, 96, 96, pixels.DetachPixelData());
        await encoder.FlushAsync();
    }
}
