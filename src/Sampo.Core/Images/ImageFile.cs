namespace Sampo.Core.Images;

/// <summary>What a file really holds, read from its first bytes rather than from its extension.</summary>
public enum ImageKind
{
    /// <summary>Not an image Sampo recognizes, or a file too short to tell.</summary>
    Unknown,
    Jpeg,
    Png,
    Bmp,
    Gif,
    Tiff,
    WebP,

    /// <summary>HEIC or AVIF, often saved by phones under a .jpg name. Windows draws them only with an optional codec.</summary>
    Heif,
}

/// <summary>
/// Checks that a file can become a wallpaper before Windows is given it: when Windows cannot decode the file,
/// it does not report an error but paints the desktop in its background color, usually black.
/// </summary>
public static class ImageFile
{
    private const int HeaderLength = 32;

    /// <summary>Kinds Windows draws as wallpaper without extra codecs (WebP is built in since Windows 10 1809).</summary>
    public static readonly IReadOnlySet<ImageKind> WallpaperKinds = new HashSet<ImageKind>
    {
        ImageKind.Jpeg, ImageKind.Png, ImageKind.Bmp, ImageKind.Gif, ImageKind.Tiff, ImageKind.WebP,
    };

    /// <summary>
    /// True when the file exists, is not empty and starts like an image Windows can use as wallpaper.
    /// Reading the first bytes also brings back files that a cloud drive (OneDrive) keeps online only.
    /// </summary>
    public static bool IsUsableWallpaper(string path) => WallpaperKinds.Contains(Detect(path));

    /// <summary>The kind of image in the file, or <see cref="ImageKind.Unknown"/> if it is missing, unreadable or something else.</summary>
    public static ImageKind Detect(string path)
    {
        try
        {
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, HeaderLength);
            var header = new byte[HeaderLength];
            var read = 0;
            while (read < header.Length)
            {
                var n = stream.Read(header, read, header.Length - read);
                if (n == 0)
                {
                    break;
                }

                read += n;
            }

            return Detect(header.AsSpan(0, read));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            return ImageKind.Unknown;
        }
    }

    /// <summary>The kind of image whose file starts with <paramref name="header"/>.</summary>
    public static ImageKind Detect(ReadOnlySpan<byte> header)
    {
        if (header.Length >= 3 && header[0] == 0xFF && header[1] == 0xD8 && header[2] == 0xFF)
        {
            return ImageKind.Jpeg;
        }

        if (header.StartsWith(new byte[] { 0x89, (byte)'P', (byte)'N', (byte)'G', 0x0D, 0x0A, 0x1A, 0x0A }))
        {
            return ImageKind.Png;
        }

        if (header.Length >= 14 && header[0] == (byte)'B' && header[1] == (byte)'M')
        {
            return ImageKind.Bmp;
        }

        if (header.StartsWith("GIF87a"u8) || header.StartsWith("GIF89a"u8))
        {
            return ImageKind.Gif;
        }

        if (header.StartsWith("II*\0"u8) || header.StartsWith("MM\0*"u8))
        {
            return ImageKind.Tiff;
        }

        if (header.Length >= 12 && header.StartsWith("RIFF"u8) && header.Slice(8, 4).SequenceEqual("WEBP"u8))
        {
            return ImageKind.WebP;
        }

        if (header.Length >= 12 && header.Slice(4, 4).SequenceEqual("ftyp"u8))
        {
            var brand = header.Slice(8, 4);
            if (brand.SequenceEqual("heic"u8) || brand.SequenceEqual("heix"u8) || brand.SequenceEqual("hevc"u8)
                || brand.SequenceEqual("heim"u8) || brand.SequenceEqual("heis"u8) || brand.SequenceEqual("mif1"u8)
                || brand.SequenceEqual("msf1"u8) || brand.SequenceEqual("avif"u8) || brand.SequenceEqual("avis"u8))
            {
                return ImageKind.Heif;
            }
        }

        return ImageKind.Unknown;
    }
}
