using Sampo.Core.Images;

namespace Sampo.Core.Tests;

public class ImageFileTests
{
    // First bytes of real files of each kind.
    public static readonly TheoryData<byte[], ImageKind> Headers = new()
    {
        { new byte[] { 0xFF, 0xD8, 0xFF, 0xE0, 0, 0x10, (byte)'J', (byte)'F', (byte)'I', (byte)'F' }, ImageKind.Jpeg },
        { new byte[] { 0x89, (byte)'P', (byte)'N', (byte)'G', 0x0D, 0x0A, 0x1A, 0x0A, 0, 0, 0, 0x0D }, ImageKind.Png },
        { new byte[] { (byte)'B', (byte)'M', 0x36, 0, 0x0C, 0, 0, 0, 0, 0, 0x36, 0, 0, 0 }, ImageKind.Bmp },
        { "GIF89a\u0001\0\u0001\0"u8.ToArray(), ImageKind.Gif },
        { new byte[] { (byte)'I', (byte)'I', 0x2A, 0, 8, 0, 0, 0 }, ImageKind.Tiff },
        { new byte[] { (byte)'M', (byte)'M', 0, 0x2A, 0, 0, 0, 8 }, ImageKind.Tiff },
        { "RIFF$\0\0\0WEBPVP8 "u8.ToArray(), ImageKind.WebP },
        { new byte[] { 0, 0, 0, 0x18 }.Concat("ftypheic\0\0\0\0"u8.ToArray()).ToArray(), ImageKind.Heif },
        { new byte[] { 0, 0, 0, 0x1C }.Concat("ftypavif\0\0\0\0"u8.ToArray()).ToArray(), ImageKind.Heif },
        { new byte[] { 0, 0, 0, 0x18 }.Concat("ftypmp42\0\0\0\0"u8.ToArray()).ToArray(), ImageKind.Unknown },
        { "<html><body>"u8.ToArray(), ImageKind.Unknown },
        { Array.Empty<byte>(), ImageKind.Unknown },
        { new byte[] { 0xFF, 0xD8 }, ImageKind.Unknown },
    };

    [Theory]
    [MemberData(nameof(Headers))]
    public void Recognizes_images_by_their_first_bytes(byte[] header, ImageKind expected)
    {
        Assert.Equal(expected, ImageFile.Detect(header));
    }

    [Fact]
    public void A_jpeg_file_is_usable_whatever_its_extension()
    {
        using var dir = new TempDir();
        var file = Path.Combine(dir.Path, "photo.png");
        File.WriteAllBytes(file, new byte[] { 0xFF, 0xD8, 0xFF, 0xDB, 0, 0x43, 0 });

        Assert.True(ImageFile.IsUsableWallpaper(file));
    }

    [Fact]
    public void A_phone_photo_in_heic_named_jpg_is_not_usable()
    {
        using var dir = new TempDir();
        var file = Path.Combine(dir.Path, "IMG_0001.jpg");
        File.WriteAllBytes(file, new byte[] { 0, 0, 0, 0x18 }.Concat("ftypheic\0\0\0\0mif1heic"u8.ToArray()).ToArray());

        Assert.Equal(ImageKind.Heif, ImageFile.Detect(file));
        Assert.False(ImageFile.IsUsableWallpaper(file));
    }

    [Fact]
    public void Empty_missing_or_damaged_files_are_not_usable()
    {
        using var dir = new TempDir();
        var empty = Path.Combine(dir.Path, "empty.jpg");
        File.WriteAllBytes(empty, Array.Empty<byte>());
        var text = Path.Combine(dir.Path, "page.jpg");
        File.WriteAllText(text, "<html>this was a web page saved as .jpg</html>");

        Assert.False(ImageFile.IsUsableWallpaper(empty));
        Assert.False(ImageFile.IsUsableWallpaper(text));
        Assert.False(ImageFile.IsUsableWallpaper(Path.Combine(dir.Path, "gone.jpg")));
        Assert.False(ImageFile.IsUsableWallpaper(dir.Path));
    }
}
