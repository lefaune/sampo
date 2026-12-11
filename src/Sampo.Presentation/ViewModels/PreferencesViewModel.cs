using System.Windows.Input;
using Sampo.Core.Settings;
using Sampo.Presentation.Localization;
using Sampo.Presentation.Mvvm;
using Sampo.Presentation.Services;

namespace Sampo.Presentation.ViewModels;

/// <summary>Language, theme, start with Windows, and about.</summary>
public sealed class PreferencesViewModel : ObservableObject
{
    /// <summary>Language names are written in their own language, so anyone can find theirs.</summary>
    private static readonly string[] NativeNames = { "Français", "English", "Deutsch" };

    private readonly SampoController _controller;
    private readonly IStartupRegistration _startup;
    private readonly Action<string> _reportStartupError;

    internal PreferencesViewModel(SampoController controller, UiText text, IStartupRegistration startup, IShellLauncher? shell, string version, Action<string> reportStartupError)
    {
        _controller = controller;
        Text = text;
        _startup = startup;
        _reportStartupError = reportStartupError;
        Version = version;
        OpenDataFolderCommand = new RelayCommand(() => shell?.Reveal(controller.DataFolder));
    }

    public UiText Text { get; }

    /// <summary>"Windows language", then the languages in <see cref="UiSettings.Languages"/> order.</summary>
    public IReadOnlyList<string> LanguageNames => new[] { Text.LanguageSystem }.Concat(NativeNames).ToList();

    public int LanguageIndex
    {
        get => UiSettings.Languages.ToList().IndexOf(_controller.Settings.Ui.Language) + 1;
        set
        {
            if (value < 0 || value > UiSettings.Languages.Count || value == LanguageIndex)
            {
                return;
            }

            _controller.UpdateSettings(s => s.Ui.Language = value == 0 ? string.Empty : UiSettings.Languages[value - 1]);
        }
    }

    /// <summary>"Same as Windows", then the themes in <see cref="UiSettings.Themes"/> order.</summary>
    public IReadOnlyList<string> ThemeNames => new[] { Text.ThemeSystem, Text.ThemeLight, Text.ThemeDark };

    public int ThemeIndex
    {
        get => UiSettings.Themes.ToList().IndexOf(_controller.Settings.Ui.Theme) + 1;
        set
        {
            if (value < 0 || value > UiSettings.Themes.Count || value == ThemeIndex)
            {
                return;
            }

            _controller.UpdateSettings(s => s.Ui.Theme = value == 0 ? string.Empty : UiSettings.Themes[value - 1]);
        }
    }

    public bool StartWithWindows
    {
        get => _startup.IsEnabled;
        set
        {
            if (value == _startup.IsEnabled)
            {
                return;
            }

            try
            {
                _startup.SetEnabled(value);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException)
            {
                _reportStartupError(ex.Message);
            }

            OnPropertyChanged();
        }
    }

    public string DataFolder => _controller.DataFolder;

    public ICommand OpenDataFolderCommand { get; }

    public string Version { get; }

    public string VersionText => Text.Format(Text.Version, Version);

    internal void RefreshTexts() => OnPropertyChanged(string.Empty);
}
