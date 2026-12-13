using System.Globalization;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Testing;
using Microsoft.Extensions.Time.Testing;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Shouldly;
using eBRestarter.Application.Common.ObjectArchetypes.Constants;
using eBRestarter.Presentation.BehavioralComponents.Providers;
using eBRestarter.Presentation.BehavioralComponents.Providers.Interfaces;
using eBRestarter.XUnit.Test.MutationTests.Presentation.TestDoubles;

namespace eBRestarter.XUnit.Test.MutationTests.Presentation.Providers;

[Trait("Category", "Mutation")]
public sealed class LocalizationProviderMutationTests
{
    private const int MaxCacheEntries = 500;

    private static readonly TimeSpan FoundTextLifetime = TimeSpan.FromHours(1);
    private static readonly TimeSpan MissingTextLifetime = TimeSpan.FromMinutes(5);
    private static readonly TimeSpan OneTick = TimeSpan.FromTicks(1);

    private readonly FakeLogger<LocalizationProvider> _logger = new();
    private readonly IStringResourceSource _source = Substitute.For<IStringResourceSource>();
    private readonly FakeTimeProvider _time = new();

    public LocalizationProviderMutationTests()
    {
        _source.LanguageOverride.Returns("de-DE");
        _source.FindString(Arg.Any<string>()).Returns(call => "Text of " + call.Arg<string>());
    }

    private LocalizationProvider Create() => new(_source, _logger, _time);

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void RetrieveString_ShouldReturnAnEmptyTextWithoutALookup_WhenTheKeyIsBlank(string? key)
    {
        LocalizationProvider sut = Create();

        sut.RetrieveString(key!).ShouldBeEmpty();

        _source.DidNotReceiveWithAnyArgs().FindString(default!);
        sut.CacheMisses.ShouldBe(0);
    }

    [Fact]
    public void RetrieveString_ShouldReturnTheTextOfTheResources()
    {
        LocalizationProvider sut = Create();

        sut.RetrieveString("General_Yes").ShouldBe("Text of General_Yes");
    }

    [Fact]
    public void RetrieveString_ShouldReadTheResourcesOnlyOnce_WhileTheTextIsCached()
    {
        LocalizationProvider sut = Create();

        sut.RetrieveString("General_Yes");
        sut.RetrieveString("General_Yes").ShouldBe("Text of General_Yes");

        _source.Received(1).FindString("General_Yes");
        sut.CacheMisses.ShouldBe(1);
        sut.CacheHits.ShouldBe(1);
        sut.CachedEntriesCount.ShouldBe(1);
    }

    [Fact]
    public void RetrieveString_ShouldKeepAFoundText_UntilJustBeforeAnHourHasPassed()
    {
        LocalizationProvider sut = Create();
        sut.RetrieveString("General_Yes");

        _time.Advance(FoundTextLifetime - OneTick);
        sut.RetrieveString("General_Yes");

        _source.Received(1).FindString("General_Yes");
        sut.CacheHits.ShouldBe(1);
        sut.CacheEvictions.ShouldBe(0);
    }

    [Fact]
    public void RetrieveString_ShouldReadAFoundTextAgain_WhenAnHourHasPassed()
    {
        LocalizationProvider sut = Create();
        sut.RetrieveString("General_Yes");
        _source.FindString("General_Yes").Returns("Ja");

        _time.Advance(FoundTextLifetime);

        sut.RetrieveString("General_Yes").ShouldBe("Ja");
        sut.CacheMisses.ShouldBe(2);
        sut.CacheHits.ShouldBe(0);
        sut.CacheEvictions.ShouldBe(1);
        sut.CachedEntriesCount.ShouldBe(1);
    }

    [Fact]
    public void RetrieveString_ShouldShowTheKeyInBracketsAndLogAWarning_WhenTheResourceHasNoText()
    {
        _source.FindString("Missing_Key").Returns((string?)null);
        LocalizationProvider sut = Create();

        sut.RetrieveString("Missing_Key").ShouldBe("[Missing_Key]");

        FakeLogRecord record = _logger.Collector.GetSnapshot().ShouldHaveSingleItem();
        record.Level.ShouldBe(LogLevel.Warning);
        record.Id.Id.ShouldBe(LogEventIds.UserInterface.LocalizationLookupFailed);
        record.Exception.ShouldBeNull();
    }

    [Fact]
    public void RetrieveString_ShouldShowTheKeyInBracketsAndLogTheFailure_WhenTheLookupThrows()
    {
        InvalidOperationException failure = new("Unknown resource");
        _source.FindString("Broken_Key").Throws(failure);
        LocalizationProvider sut = Create();

        sut.RetrieveString("Broken_Key").ShouldBe("[Broken_Key]");

        FakeLogRecord record = _logger.Collector.GetSnapshot().ShouldHaveSingleItem();
        record.Level.ShouldBe(LogLevel.Warning);
        record.Id.Id.ShouldBe(LogEventIds.UserInterface.LocalizationLookupFailed);
        record.Exception.ShouldBeSameAs(failure);
    }

    [Fact]
    public void RetrieveString_ShouldKeepAMissingText_UntilJustBeforeFiveMinutesHavePassed()
    {
        _source.FindString("Missing_Key").Returns((string?)null);
        LocalizationProvider sut = Create();
        sut.RetrieveString("Missing_Key");

        _time.Advance(MissingTextLifetime - OneTick);

        sut.RetrieveString("Missing_Key").ShouldBe("[Missing_Key]");
        _source.Received(1).FindString("Missing_Key");
    }

    [Fact]
    public void RetrieveString_ShouldLookUpAMissingTextAgain_WhenFiveMinutesHavePassed()
    {
        _source.FindString("Missing_Key").Returns((string?)null, "Now translated");
        LocalizationProvider sut = Create();
        sut.RetrieveString("Missing_Key");

        _time.Advance(MissingTextLifetime);

        sut.RetrieveString("Missing_Key").ShouldBe("Now translated");
        sut.CacheEvictions.ShouldBe(1);
    }

    [Fact]
    public void RetrieveString_ShouldUseTheShortLifetime_WhenAFoundTextStartsWithABracket()
    {
        _source.FindString("Beta_Label").Returns("[Beta] Label", "[Beta] New label");
        LocalizationProvider sut = Create();
        sut.RetrieveString("Beta_Label");

        _time.Advance(MissingTextLifetime);

        sut.RetrieveString("Beta_Label").ShouldBe("[Beta] New label");
        _logger.Collector.GetSnapshot().ShouldBeEmpty();
    }

    [Fact]
    public void Constructor_ShouldUseTheLanguageTheUserChose()
    {
        _source.LanguageOverride.Returns("en-US");

        Create();

        _source.Received(1).UseLanguage("en-US");
    }

    [Theory]
    [InlineData("")]
    [InlineData(null)]
    public void Constructor_ShouldUseTheUiLanguageOfTheThread_WhenTheUserChoseNone(string? languageOverride)
    {
        _source.LanguageOverride.Returns(languageOverride!);
        using CultureScope culture = new(new CultureInfo("de-DE"));

        Create();

        _source.Received(1).UseLanguage("de-DE");
    }

    [Fact]
    public void RetrieveString_ShouldKeepTheLanguageAndTheCache_WhileTheLanguageStaysTheSame()
    {
        LocalizationProvider sut = Create();

        sut.RetrieveString("General_Yes");
        sut.RetrieveString("General_Yes");

        _source.Received(1).UseLanguage(Arg.Any<string>());
        sut.CacheHits.ShouldBe(1);
    }

    [Fact]
    public void RetrieveString_ShouldSwitchTheLanguageAndEmptyTheCache_WhenTheUserChoseAnotherLanguage()
    {
        LocalizationProvider sut = Create();
        sut.RetrieveString("General_Yes");
        sut.RetrieveString("General_No");
        _source.LanguageOverride.Returns("en-US");
        _source.FindString("General_Yes").Returns("Yes");

        sut.RetrieveString("General_Yes").ShouldBe("Yes");
        sut.RetrieveString("General_Yes").ShouldBe("Yes");

        _source.Received(1).UseLanguage("de-DE");
        _source.Received(1).UseLanguage("en-US");
        sut.CacheEvictions.ShouldBe(2);
        sut.CacheMisses.ShouldBe(3);
        sut.CacheHits.ShouldBe(1);
        sut.CachedEntriesCount.ShouldBe(1);
    }

    [Fact]
    public void RetrieveString_ShouldNotEvict_WhileTheCacheHoldsFewerThanItsLimit()
    {
        LocalizationProvider sut = Create();

        FillCache(sut, MaxCacheEntries);

        sut.CachedEntriesCount.ShouldBe(MaxCacheEntries);
        sut.CacheEvictions.ShouldBe(0);
    }

    [Fact]
    public void RetrieveString_ShouldEvictHalfOfTheCache_WhenItIsFullOfValidTexts()
    {
        LocalizationProvider sut = Create();
        FillCache(sut, MaxCacheEntries);

        sut.RetrieveString("One_More");

        sut.CacheEvictions.ShouldBe(250);
        sut.CachedEntriesCount.ShouldBe(251);
    }

    [Fact]
    public void RetrieveString_ShouldOnlyRemoveExpiredTexts_WhenTheyMakeRoomInAFullCache()
    {
        LocalizationProvider sut = Create();
        FillCache(sut, MaxCacheEntries);
        _time.Advance(FoundTextLifetime);

        sut.RetrieveString("One_More");

        sut.CacheEvictions.ShouldBe(MaxCacheEntries);
        sut.CachedEntriesCount.ShouldBe(1);
    }

    [Fact]
    public void RetrieveString_ShouldKeepTheValidTexts_WhenTheExpiredOnesMakeRoomInAFullCache()
    {
        _source.FindString(Arg.Is<string>(key => key.StartsWith("Missing", StringComparison.Ordinal))).Returns((string?)null);
        LocalizationProvider sut = Create();
        for (int index = 0; index < 100; index++)
        {
            sut.RetrieveString($"Missing_{index}");
        }

        FillCache(sut, MaxCacheEntries - 100);
        _time.Advance(MissingTextLifetime);

        sut.RetrieveString("One_More");

        sut.CacheEvictions.ShouldBe(100);
        sut.CachedEntriesCount.ShouldBe(401);
    }

    [Fact]
    public void ClearCache_ShouldForgetEveryText()
    {
        LocalizationProvider sut = Create();
        sut.RetrieveString("General_Yes");

        sut.ClearCache();

        sut.CachedEntriesCount.ShouldBe(0);
        sut.RetrieveString("General_Yes");
        _source.Received(2).FindString("General_Yes");
    }

    private static void FillCache(LocalizationProvider sut, int count)
    {
        for (int index = 0; index < count; index++)
        {
            sut.RetrieveString($"Key_{index}");
        }
    }
}
