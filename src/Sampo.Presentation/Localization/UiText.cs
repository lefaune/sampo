using System.Globalization;
using System.Runtime.CompilerServices;
using Sampo.Presentation.Mvvm;

namespace Sampo.Presentation.Localization;

/// <summary>
/// The texts of the window in the chosen language, as properties to bind to. Changing <see cref="Language"/> raises
/// PropertyChanged for every property at once, so the window switches language without a restart.
/// </summary>
public sealed class UiText : ObservableObject
{
    private string _language;

    public UiText(string language = "")
    {
        _language = Resolve(language);
    }

    public static IReadOnlyList<string> Languages => Translations.Languages;

    /// <summary>"fr", "en" or "de". Setting an empty or unknown value picks the Windows display language, or English.</summary>
    public string Language
    {
        get => _language;
        set
        {
            var resolved = Resolve(value);
            if (resolved != _language)
            {
                _language = resolved;
                OnPropertyChanged(string.Empty);
            }
        }
    }

    /// <summary>The culture for numbers, dates and times in this language.</summary>
    public CultureInfo Culture => CultureInfo.GetCultureInfo(_language);

    /// <summary>The language Windows shows its own texts in, when Sampo has it; English otherwise.</summary>
    public static string SystemLanguage()
    {
        var code = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
        return Translations.Languages.Contains(code) ? code : "en";
    }

    /// <summary>The text for a key, for code that picks the key at run time.</summary>
    public string this[string key] => Translations.Texts.TryGetValue(key, out var texts) ? texts[IndexOf(_language)] : key;

    /// <summary>Fills a text such as <see cref="StatusNextAt"/> with values formatted for the language.</summary>
    public string Format(string format, params object[] args) => string.Format(Culture, format, args);

    private static string Resolve(string? language)
    {
        var code = (language ?? string.Empty).Trim().ToLowerInvariant();
        return Translations.Languages.Contains(code) ? code : SystemLanguage();
    }

    private static int IndexOf(string language)
    {
        for (var i = 0; i < Translations.Languages.Count; i++)
        {
            if (Translations.Languages[i] == language)
            {
                return i;
            }
        }

        return 1;
    }

    private string Get([CallerMemberName] string key = "") => this[key];

    public string NavGallery => Get();

    public string NavFolders => Get();

    public string NavMonitors => Get();

    public string NavRotation => Get();

    public string NavSettings => Get();

    public string NextButton => Get();

    public string PauseButton => Get();

    public string ResumeButton => Get();

    public string StatusNextAt => Get();

    public string StatusNextOn => Get();

    public string StatusPaused => Get();

    public string StatusOnDemand => Get();

    public string StatusScanning => Get();

    public string TrayNext => Get();

    public string TrayPause => Get();

    public string TrayResume => Get();

    public string TrayOpen => Get();

    public string TrayQuit => Get();

    public string GallerySearch => Get();

    public string FilterAll => Get();

    public string FilterFavorites => Get();

    public string FilterExcluded => Get();

    public string FilterRecent => Get();

    public string AllFolders => Get();

    public string GallerySummary => Get();

    public string GalleryEmpty => Get();

    public string GalleryNoFolder => Get();

    public string Favorite => Get();

    public string Unfavorite => Get();

    public string Exclude => Get();

    public string Include => Get();

    public string ShowOnAll => Get();

    public string ShowOnMonitor => Get();

    public string RevealInExplorer => Get();

    public string ThumbnailSize => Get();

    public string OnScreenNow => Get();

    public string FoldersTitle => Get();

    public string FoldersHint => Get();

    public string AddFolder => Get();

    public string RemoveFolder => Get();

    public string IncludeSubfolders => Get();

    public string FolderImageCount => Get();

    public string FolderMissing => Get();

    public string ExcludedFoldersTitle => Get();

    public string ExcludedFoldersHint => Get();

    public string AddExcludedFolder => Get();

    public string Rescan => Get();

    public string MonitorsTitle => Get();

    public string MonitorName => Get();

    public string MonitorDetails => Get();

    public string Landscape => Get();

    public string Portrait => Get();

    public string MonitorRotate => Get();

    public string MonitorAllFolders => Get();

    public string MonitorChosenFolders => Get();

    public string MonitorNext => Get();

    public string MonitorsFoldersHint => Get();

    public string MonitorsNone => Get();

    public string RotationTitle => Get();

    public string ModeInterval => Get();

    public string ModeRandom => Get();

    public string ModeOnDemand => Get();

    public string Every => Get();

    public string Between => Get();

    public string And => Get();

    public string UnitSeconds => Get();

    public string UnitMinutes => Get();

    public string UnitHours => Get();

    public string UnitDays => Get();

    public string EventsTitle => Get();

    public string OnLogon => Get();

    public string OnUnlock => Get();

    public string OnDisplayChange => Get();

    public string OnResume => Get();

    public string TimesOfDay => Get();

    public string TimesOfDayNone => Get();

    public string AddTime => Get();

    public string RemoveTime => Get();

    public string RestartTimer => Get();

    public string PauseRotation => Get();

    public string DisplayTitle => Get();

    public string DisplayDifferent => Get();

    public string DisplaySame => Get();

    public string DisplaySpan => Get();

    public string FitTitle => Get();

    public string FitFill => Get();

    public string FitFit => Get();

    public string FitStretch => Get();

    public string FitCenter => Get();

    public string FitTile => Get();

    public string PickingTitle => Get();

    public string PickingHint => Get();

    public string SettingsTitle => Get();

    public string LanguageLabel => Get();

    public string LanguageSystem => Get();

    public string ThemeLabel => Get();

    public string ThemeSystem => Get();

    public string ThemeLight => Get();

    public string ThemeDark => Get();

    public string StartWithWindows => Get();

    public string StartWithWindowsHint => Get();

    public string CloseHint => Get();

    public string DataFolder => Get();

    public string OpenDataFolder => Get();

    public string About => Get();

    public string AboutText => Get();

    public string Version => Get();

    public string ProblemNoImages => Get();

    public string ProblemRotationFailed => Get();

    public string ProblemLoadFailed => Get();

    public string ProblemSaveFailed => Get();

    public string ProblemImageMissing => Get();

    public string ProblemImageUnusable => Get();

    public string ProblemStartup => Get();
}
