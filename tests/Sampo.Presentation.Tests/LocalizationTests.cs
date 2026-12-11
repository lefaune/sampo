using System.Text.RegularExpressions;
using Sampo.Presentation.Localization;

namespace Sampo.Presentation.Tests;

public class LocalizationTests
{
    public static IEnumerable<object[]> Languages => UiText.Languages.Select(l => new object[] { l });

    [Theory]
    [MemberData(nameof(Languages))]
    public void Every_text_exists_in_every_language(string language)
    {
        var text = new UiText(language);
        var properties = typeof(UiText).GetProperties()
            .Where(p => p.PropertyType == typeof(string) && p.GetIndexParameters().Length == 0 && p.Name != nameof(UiText.Language))
            .ToList();

        Assert.Equal(Translations.Texts.Count, properties.Count);
        foreach (var property in properties)
        {
            var value = (string)property.GetValue(text)!;
            Assert.False(string.IsNullOrWhiteSpace(value), $"{property.Name} is empty in {language}");
            Assert.True(Translations.Texts.ContainsKey(property.Name), $"{property.Name} has no translation");
        }
    }

    [Fact]
    public void Placeholders_match_across_languages()
    {
        foreach (var (key, texts) in Translations.Texts)
        {
            Assert.Equal(UiText.Languages.Count, texts.Length);
            var expected = Placeholders(texts[0]);
            foreach (var t in texts)
            {
                Assert.True(expected.SetEquals(Placeholders(t)), $"{key}: \"{t}\" has other placeholders than \"{texts[0]}\"");
            }
        }

        static HashSet<string> Placeholders(string s) => Regex.Matches(s, @"\{\d+\}").Select(m => m.Value).ToHashSet();
    }

    [Fact]
    public void Switching_language_notifies_every_binding()
    {
        var text = new UiText("fr");
        var changed = new List<string?>();
        text.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

        text.Language = "de";
        text.Language = "de";

        Assert.Equal(new[] { string.Empty }, changed);
        Assert.Equal("Einstellungen", text.NavSettings);
        Assert.Equal("de", text.Culture.TwoLetterISOLanguageName);
    }

    [Fact]
    public void An_unknown_language_follows_windows_or_falls_back_to_english()
    {
        Assert.Contains(new UiText("xx").Language, UiText.Languages);
        Assert.Contains(UiText.SystemLanguage(), UiText.Languages);
    }

    [Fact]
    public async Task Choosing_a_language_in_settings_translates_the_window()
    {
        using var h = new Harness();
        await h.StartAsync();
        var raised = 0;
        h.Main.LanguageChanged += (_, _) => raised++;

        h.Main.Preferences.LanguageIndex = 3;

        Assert.Equal("de", h.ReadSettingsFile().Ui.Language);
        Assert.Equal("de", h.Main.Text.Language);
        Assert.Equal("Nächstes Bild", h.Main.Text.TrayNext);
        Assert.Equal(new[] { "Alle", "Favoriten", "Ausgeschlossen", "Zuletzt" }, h.Main.Gallery.FilterNames);
        Assert.Equal(1, raised);

        h.Main.Preferences.LanguageIndex = 1;
        Assert.Equal("Pause", h.Main.Text.PauseButton);
        Assert.Equal("Mettre en pause", h.Main.PauseMenuLabel);
        Assert.Equal(new[] { "Langue de Windows", "Français", "English", "Deutsch" }, h.Main.Preferences.LanguageNames);

        h.Main.Preferences.LanguageIndex = -1;
        Assert.Equal(1, h.Main.Preferences.LanguageIndex);
    }
}
