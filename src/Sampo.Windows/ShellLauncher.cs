using System.Diagnostics;
using System.Runtime.Versioning;
using Sampo.Presentation.Services;

namespace Sampo.Windows;

/// <summary>Opens File Explorer.</summary>
[SupportedOSPlatform("windows")]
public sealed class ShellLauncher : IShellLauncher
{
    public void Reveal(string path)
    {
        var info = new ProcessStartInfo("explorer.exe") { UseShellExecute = true };
        if (File.Exists(path))
        {
            info.ArgumentList.Add($"/select,{path}");
        }
        else if (Directory.Exists(path))
        {
            info.ArgumentList.Add(path);
        }
        else
        {
            return;
        }

        try
        {
            Process.Start(info)?.Dispose();
        }
        catch (System.ComponentModel.Win32Exception)
        {
            // Explorer could not start; nothing useful to tell the user.
        }
    }
}
