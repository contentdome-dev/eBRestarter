using eBRestarter.Core.Application.Settings.ObjectArchetypes.DTOs;
using eBRestarter.Core.Application.Settings.Ports.Inbound;

namespace eBRestarter.Core.Application.Settings.BehavioralComponents.Providers;

public sealed class StartupConfigProvider(IInboundPortSettingsStore settingsStore) : IInboundPortStartupConfigProvider
{
    private const int GermanLanguageIndex = 0;
    private const string DefaultEnglishCultureCode = "en-US";
    private const string DefaultGermanCultureCode = "de-DE";
    private const string DefaultThemeName = "Light";

    private readonly IInboundPortSettingsStore _settingsStore = settingsStore;

    public StartupDisplayPreferences RetrieveStartupPreferences()
    {
        var settings = _settingsStore.Current.Settings;

        string languageCode = settings.Language == GermanLanguageIndex
            ? DefaultGermanCultureCode
            : DefaultEnglishCultureCode;

        string themeName = string.IsNullOrWhiteSpace(settings.Theme)
            ? DefaultThemeName
            : settings.Theme;

        return new StartupDisplayPreferences(languageCode, themeName);
    }
}
