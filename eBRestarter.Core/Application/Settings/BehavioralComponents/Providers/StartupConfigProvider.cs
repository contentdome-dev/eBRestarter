using eBRestarter.Application.Settings.ObjectArchetypes.DTOs;
using eBRestarter.Application.Settings.Ports.Inbound;
using eBRestarter.Domain.ValueObjects;

namespace eBRestarter.Application.Settings.BehavioralComponents.Providers;

public sealed class StartupConfigProvider : IInboundPortStartupConfigProvider
{
    private const int GermanLanguageIndex = 0;
    private const string DefaultEnglishCultureCode = "en-US";
    private const string DefaultGermanCultureCode = "de-DE";
    private const string DefaultThemeName = "Light";

    private readonly IInboundPortSettingsStore _settingsStore;

    public StartupConfigProvider(IInboundPortSettingsStore settingsStore)
    {
        _settingsStore = settingsStore;
    }

    public StartupDisplayPreferences RetrieveStartupPreferences()
    {
        GeneralSettings settings = _settingsStore.Current.Settings;

        string languageCode = settings.Language == GermanLanguageIndex
            ? DefaultGermanCultureCode
            : DefaultEnglishCultureCode;

        string themeName = string.IsNullOrWhiteSpace(settings.Theme)
            ? DefaultThemeName
            : settings.Theme;

        return new StartupDisplayPreferences(languageCode, themeName);
    }
}
