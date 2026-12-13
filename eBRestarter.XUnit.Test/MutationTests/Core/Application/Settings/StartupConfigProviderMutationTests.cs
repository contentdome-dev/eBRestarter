using Shouldly;
using eBRestarter.Application.Settings.BehavioralComponents.Providers;
using eBRestarter.Application.Settings.ObjectArchetypes.DTOs;
using eBRestarter.Domain.ValueObjects;
using eBRestarter.XUnit.Test.Shared.TestDoubles;

namespace eBRestarter.XUnit.Test.MutationTests.Core.Application.Settings;

[Trait("Category", "Mutation")]
public sealed class StartupConfigProviderMutationTests
{
    private static StartupDisplayPreferences Retrieve(int language, string theme)
    {
        (eBRestarter.Application.Settings.BehavioralComponents.Services.SettingsStoreService? store, InMemoryAppConfigRepository _) = InMemoryAppConfigRepository.CreateStore(new AppConfig
        {
            Settings = new GeneralSettings { Language = language, Theme = theme },
        });

        return new StartupConfigProvider(store).RetrieveStartupPreferences();
    }

    [Theory]
    [InlineData(0, "de-DE")]
    [InlineData(1, "en-US")]
    [InlineData(2, "en-US")]
    public void RetrieveStartupPreferences_ShouldUseGermanOnlyForTheFirstLanguage(int language, string expectedCulture)
    {
        Retrieve(language, "Dark").LanguageCode.ShouldBe(expectedCulture);
    }

    [Theory]
    [InlineData("Dark", "Dark")]
    [InlineData("", "Light")]
    [InlineData("   ", "Light")]
    public void RetrieveStartupPreferences_ShouldFallBackToTheLightTheme_WhenNoThemeIsStored(string theme, string expectedTheme)
    {
        Retrieve(0, theme).ThemeName.ShouldBe(expectedTheme);
    }
}
