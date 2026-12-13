using System.Collections.Generic;

using eBRestarter.Presentation.BehavioralComponents.Providers.Interfaces;
using eBRestarter.Presentation.ObjectArchetypes.DTOs.Options;
using eBRestarter.Presentation.ObjectArchetypes.Enums;

namespace eBRestarter.Presentation.BehavioralComponents.Providers;

/// <summary>
/// The localized choices of the option pages. The language names fall back to their own names, so the user can
/// always find the language back, even if a translation is missing.
/// </summary>
public sealed class UIOptionsProvider : IUIOptionsProvider
{
    private const char FallbackBracket = '[';
    private const string FallbackDeutsch = "Deutsch";
    private const string FallbackEnglish = "English";

    private const string KeyBrowserCacheOption0 = "BrowserCacheOption_0";
    private const string KeyBrowserCacheOption1 = "BrowserCacheOption_1";
    private const string KeyBrowserCacheOption3 = "BrowserCacheOption_3";
    private const string KeyBrowserCacheOption7 = "BrowserCacheOption_7";
    private const string KeyBrowserCacheOption14 = "BrowserCacheOption_14";

    private const string KeyLangEnglish = "Lang_English";
    private const string KeyLangGerman = "Lang_German";

    private const string KeyRestartOption0 = "RestartOption_0";
    private const string KeyRestartOption1 = "RestartOption_1";
    private const string KeyRestartOption3 = "RestartOption_3";
    private const string KeyRestartOption7 = "RestartOption_7";
    private const string KeyRestartOption14 = "RestartOption_14";

    private const string KeyThemeDark = "Theme_Dark";
    private const string KeyThemeLight = "Theme_Light";

    private readonly ILocalizationProvider _localization;

    public UIOptionsProvider(ILocalizationProvider localization)
    {
        _localization = localization;
    }

    /// <summary>
    /// A missing translation comes back as "[key]" from <see cref="ILocalizationProvider.RetrieveString"/>.
    /// </summary>
    public IEnumerable<LanguageOption> GetAvailableLanguages()
    {
        string germanName = _localization.RetrieveString(KeyLangGerman);

        string englishName = _localization.RetrieveString(KeyLangEnglish);

        if (germanName.StartsWith(FallbackBracket))
        {
            germanName = FallbackDeutsch;
        }

        if (englishName.StartsWith(FallbackBracket))
        {
            englishName = FallbackEnglish;
        }

        return (LanguageOption[])[new(germanName, 0), new(englishName, 1)];
    }

    public IEnumerable<ComputerRestartOption> GetComputerRestartOptions()
    {
        return (ComputerRestartOption[])
        [
            new(_localization.RetrieveString(KeyRestartOption0), 0),
            new(_localization.RetrieveString(KeyRestartOption1), 1),
            new(_localization.RetrieveString(KeyRestartOption3), 3),
            new(_localization.RetrieveString(KeyRestartOption7), 7),
            new(_localization.RetrieveString(KeyRestartOption14), 14)
        ];
    }

    public IEnumerable<BrowserCacheDeleteOption> GetBrowserCacheOptions()
    {
        return (BrowserCacheDeleteOption[])
        [
            new(_localization.RetrieveString(KeyBrowserCacheOption0), 0),
            new(_localization.RetrieveString(KeyBrowserCacheOption1), 1),
            new(_localization.RetrieveString(KeyBrowserCacheOption3), 3),
            new(_localization.RetrieveString(KeyBrowserCacheOption7), 7),
            new(_localization.RetrieveString(KeyBrowserCacheOption14), 14)
        ];
    }

    public IEnumerable<ThemeOption> GetAvailableThemes()
    {
        return (ThemeOption[])
        [
            new(_localization.RetrieveString(KeyThemeLight), AppTheme.Light),
            new(_localization.RetrieveString(KeyThemeDark), AppTheme.Dark)
        ];
    }
}
