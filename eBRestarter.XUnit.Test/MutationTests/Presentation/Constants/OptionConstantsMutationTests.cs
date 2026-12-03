using Shouldly;
using eBRestarter.Presentation.ObjectArchetypes.Constants;
using eBRestarter.Presentation.ObjectArchetypes.DTOs.Options;

namespace eBRestarter.XUnit.Test.MutationTests.Presentation.Constants;

/// <summary>
/// The README offers PC restarts and browser cleanups "daily or every 3, 7 or 14 days", each can be switched off.
/// </summary>
[Trait("Category", "Mutation")]
public sealed class OptionConstantsMutationTests
{
    [Fact]
    public void ComputerRestartOptions_ShouldOfferOffDailyAndEvery3_7And14Days()
    {
        ComputerRestartConstants.Options.ShouldBe(new[]
        {
            new ComputerRestartOption("Computer nicht neustarten", 0),
            new ComputerRestartOption("Computer jeden Tag neustarten", 1),
            new ComputerRestartOption("Computer alle 3 Tage neustarten", 3),
            new ComputerRestartOption("Computer alle 7 Tage neustarten", 7),
            new ComputerRestartOption("Computer alle 14 Tage neustarten", 14),
        });
    }

    [Fact]
    public void BrowserCacheOptions_ShouldOfferOffDailyAndEvery3_7And14Days()
    {
        BrowserCacheConstants.Options.ShouldBe(new[]
        {
            new BrowserCacheDeleteOption("Cache und Cookies nicht löschen", 0),
            new BrowserCacheDeleteOption("Cache und Cookies jeden Tag löschen", 1),
            new BrowserCacheDeleteOption("Cache und Cookies alle 3 Tage löschen", 3),
            new BrowserCacheDeleteOption("Cache und Cookies alle 7 Tage löschen", 7),
            new BrowserCacheDeleteOption("Cache und Cookies alle 14 Tage löschen", 14),
        });
    }

    [Fact]
    public void LanguageOptions_ShouldOfferGermanAndEnglish()
    {
        LanguageSelectionConstants.Options.ShouldBe(new[]
        {
            new LanguageOption("Deutsch", 0),
            new LanguageOption("Englisch", 1),
        });
    }
}
