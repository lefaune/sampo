using Sampo.Core.Images;

namespace Sampo.Core.Tests;

internal static class TestPaths
{
    public static readonly string Root = PathComparer.Normalize(Path.Combine(Path.GetTempPath(), "sampo-virtual"));

    public static string P(params string[] parts) => PathComparer.Normalize(Path.Combine(new[] { Root }.Concat(parts).ToArray()));

    public static List<string> Gallery(int count, string folder = "pics") =>
        Enumerable.Range(0, count).Select(i => P(folder, $"img{i:D3}.jpg")).ToList();
}

internal sealed class TempDir : IDisposable
{
    public TempDir()
    {
        Path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "sampo-tests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path);
    }

    public string Path { get; }

    public string Touch(params string[] parts)
    {
        var file = System.IO.Path.Combine(new[] { Path }.Concat(parts).ToArray());
        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(file)!);
        File.WriteAllBytes(file, new byte[] { 1 });
        return file;
    }

    public void Dispose()
    {
        try
        {
            Directory.Delete(Path, recursive: true);
        }
        catch (IOException)
        {
        }
    }
}
