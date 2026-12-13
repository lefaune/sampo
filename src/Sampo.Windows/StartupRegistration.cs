using System.Runtime.Versioning;
using Microsoft.Win32;
using Sampo.Presentation.Services;

namespace Sampo.Windows;

/// <summary>
/// Starts Sampo at sign-in through HKCU\...\Run, which needs no administrator rights.
/// Also honours the switch in Task Manager's "Startup apps" (StartupApproved), which can turn the entry off.
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class StartupRegistration : IStartupRegistration
{
    public const string TrayArgument = "--tray";

    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ApprovedKey = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run";

    private readonly string _valueName;
    private readonly string _command;

    /// <param name="executablePath">The program to start, normally <see cref="Environment.ProcessPath"/>.</param>
    public StartupRegistration(string executablePath, string valueName = "Sampo")
    {
        _valueName = valueName;
        _command = $"\"{executablePath}\" {TrayArgument}";
    }

    public bool IsEnabled
    {
        get
        {
            using var run = Registry.CurrentUser.OpenSubKey(RunKey);
            if (run?.GetValue(_valueName) is not string value || string.IsNullOrWhiteSpace(value))
            {
                return false;
            }

            // Task Manager writes 12 bytes; an odd first byte means turned off there.
            using var approved = Registry.CurrentUser.OpenSubKey(ApprovedKey);
            return approved?.GetValue(_valueName) is not byte[] { Length: > 0 } state || (state[0] & 1) == 0;
        }
    }

    public void SetEnabled(bool enabled)
    {
        using var run = Registry.CurrentUser.CreateSubKey(RunKey, writable: true);
        if (enabled)
        {
            run.SetValue(_valueName, _command, RegistryValueKind.String);
            using var approved = Registry.CurrentUser.OpenSubKey(ApprovedKey, writable: true);
            approved?.DeleteValue(_valueName, throwOnMissingValue: false);
        }
        else
        {
            run.DeleteValue(_valueName, throwOnMissingValue: false);
        }
    }

    /// <summary>Points an existing entry at this copy of Sampo, in case it was moved or updated.</summary>
    public void Refresh()
    {
        using var run = Registry.CurrentUser.OpenSubKey(RunKey, writable: true);
        if (run?.GetValue(_valueName) is string current && !string.IsNullOrWhiteSpace(current) && !string.Equals(current, _command, StringComparison.OrdinalIgnoreCase))
        {
            run.SetValue(_valueName, _command, RegistryValueKind.String);
        }
    }
}
