using NSubstitute;
using Shouldly;
using eBRestarter.Presentation.BehavioralComponents.Providers;
using eBRestarter.Presentation.BehavioralComponents.Providers.Interfaces;
using eBRestarter.Presentation.ObjectArchetypes.DTOs.Options;
using eBRestarter.Presentation.ObjectArchetypes.Enums;

namespace eBRestarter.XUnit.Test.MutationTests.Presentation.Providers;

[Trait("Category", "Mutation")]
public sealed class UIOptionsProviderMutationTests
{
    private readonly ILocalizationProvider _localization = Substitute.For<ILocalizationProvider>();

    public UIOptionsProviderMutationTests()
    {
        _localization.RetrieveString(Arg.Any<string>()).Returns(call => "Text of " + call.Arg<string>());
    }

    private UIOptionsProvider Create() => new(_localization);

    [Fact]
    public void GetAvailableLanguages_ShouldOfferGermanFirstAndEnglishSecond_WithTheirLocalizedNames()
    {
        IEnumerable<LanguageOption> languages = Create().GetAvailableLanguages();

        languages.ShouldBe(new[]
        {
            new LanguageOption("Text of Lang_German", 0),
            new LanguageOption("Text of Lang_English", 1),
        });
    }

    [Theory]
    [InlineData(true, false, "Deutsch", "Text of Lang_English")]
    [InlineData(false, true, "Text of Lang_German", "English")]
    [InlineData(true, true, "Deutsch", "English")]
    public void GetAvailableLanguages_ShouldUseTheOwnNameOfALanguage_WhenItsTranslationIsMissing(
        bool germanMissing,
        bool englishMissing,
        string expectedGerman,
        string expectedEnglish)
    {
        if (germanMissing)
        {
            _localization.RetrieveString("Lang_German").Returns("[Lang_German]");
        }

        if (englishMissing)
        {
            _localization.RetrieveString("Lang_English").Returns("[Lang_English]");
        }

        IEnumerable<LanguageOption> languages = Create().GetAvailableLanguages();

        languages.Select(language => language.DisplayText).ShouldBe(new[] { expectedGerman, expectedEnglish });
    }

    [Fact]
    public void GetComputerRestartOptions_ShouldOfferTheIntervalsInDays()
    {
        IEnumerable<ComputerRestartOption> options = Create().GetComputerRestartOptions();

        options.ShouldBe(new[]
        {
            new ComputerRestartOption("Text of RestartOption_0", 0),
            new ComputerRestartOption("Text of RestartOption_1", 1),
            new ComputerRestartOption("Text of RestartOption_3", 3),
            new ComputerRestartOption("Text of RestartOption_7", 7),
            new ComputerRestartOption("Text of RestartOption_14", 14),
        });
    }

    [Fact]
    public void GetBrowserCacheOptions_ShouldOfferTheIntervalsInDays()
    {
        IEnumerable<BrowserCacheDeleteOption> options = Create().GetBrowserCacheOptions();

        options.ShouldBe(new[]
        {
            new BrowserCacheDeleteOption("Text of BrowserCacheOption_0", 0),
            new BrowserCacheDeleteOption("Text of BrowserCacheOption_1", 1),
            new BrowserCacheDeleteOption("Text of BrowserCacheOption_3", 3),
            new BrowserCacheDeleteOption("Text of BrowserCacheOption_7", 7),
            new BrowserCacheDeleteOption("Text of BrowserCacheOption_14", 14),
        });
    }

    [Fact]
    public void GetAvailableThemes_ShouldOfferTheLightAndTheDarkTheme()
    {
        IEnumerable<ThemeOption> themes = Create().GetAvailableThemes();

        themes.ShouldBe(new[]
        {
            new ThemeOption("Text of Theme_Light", AppTheme.Light),
            new ThemeOption("Text of Theme_Dark", AppTheme.Dark),
        });
    }
}
