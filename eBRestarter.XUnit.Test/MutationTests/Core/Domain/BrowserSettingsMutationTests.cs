using Microsoft.Extensions.Time.Testing;
using Shouldly;
using eBRestarter.Domain.ValueObjects;

namespace eBRestarter.XUnit.Test.MutationTests.Core.Domain;

[Trait("Category", "Mutation")]
public sealed class BrowserSettingsMutationTests
{
    private readonly FakeTimeProvider _timeProvider = new(new DateTimeOffset(2027, 1, 15, 18, 0, 0, TimeSpan.Zero));

    [Fact]
    public void Constructor_ShouldSelectNoBrowserAndNoCleanup()
    {
        BrowserSettings settings = new();

        settings.Selected.ShouldBe(string.Empty);
        settings.RuntimeHours.ShouldBe(1);
        settings.RuntimePauseSeconds.ShouldBe(20);
        settings.DeleteBrowserCacheIntervalDays.ShouldBe(0);
    }

    [Fact]
    public void WithCleanupInterval_ShouldScheduleTheCleanupIntervalDaysFromToday()
    {
        BrowserSettings settings = new BrowserSettings().WithCleanupInterval(7, _timeProvider);

        settings.DeleteBrowserCacheIntervalDays.ShouldBe(7);
        settings.NextBrowserDeleteCacheDate.ShouldBe(new DateTime(2027, 1, 22));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-2)]
    public void WithCleanupInterval_ShouldDisableTheCleanup_WhenTheIntervalIsNotPositive(int intervalDays)
    {
        BrowserSettings settings = new BrowserSettings { NextBrowserDeleteCacheDate = new DateTime(2027, 1, 20) }
            .WithCleanupInterval(intervalDays, _timeProvider);

        settings.DeleteBrowserCacheIntervalDays.ShouldBe(0);
        settings.NextBrowserDeleteCacheDate.ShouldBe(DateTime.MinValue);
    }

    [Fact]
    public void WithCleanupInterval_ShouldThrow_WhenTheTimeProviderIsMissing()
    {
        Should.Throw<ArgumentNullException>(() => new BrowserSettings().WithCleanupInterval(7, null!));
    }

    [Theory]
    [InlineData(-1, false)]
    [InlineData(0, false)]
    [InlineData(1, true)]
    [InlineData(2, true)]
    public void IsCleanupEnabled_ShouldBeTrue_OnlyForAPositiveInterval(int intervalDays, bool expected)
    {
        new BrowserSettings { DeleteBrowserCacheIntervalDays = intervalDays }.IsCleanupEnabled.ShouldBe(expected);
    }

    [Theory]
    [InlineData(0, 19, 2, 1, 20, 3)]
    [InlineData(1, 20, 0, 1, 20, 0)]
    [InlineData(12, 60, 14, 12, 60, 14)]
    [InlineData(13, 61, 30, 12, 60, 14)]
    [InlineData(-3, -1, -7, 1, 20, 0)]
    [InlineData(6, 45, 7, 6, 45, 7)]
    public void Normalize_ShouldMoveTheValuesIntoTheOfferedRanges(
        int runtimeHours, int pauseSeconds, int intervalDays, int expectedHours, int expectedPause, int expectedInterval)
    {
        DateTime nextCleanup = new(2027, 1, 20);

        BrowserSettings normalized = new BrowserSettings
        {
            Selected = "Brave",
            RuntimeHours = runtimeHours,
            RuntimePauseSeconds = pauseSeconds,
            DeleteBrowserCacheIntervalDays = intervalDays,
            NextBrowserDeleteCacheDate = nextCleanup,
        }.Normalize();

        normalized.RuntimeHours.ShouldBe(expectedHours);
        normalized.RuntimePauseSeconds.ShouldBe(expectedPause);
        normalized.DeleteBrowserCacheIntervalDays.ShouldBe(expectedInterval);
        normalized.Selected.ShouldBe("Brave");
        normalized.NextBrowserDeleteCacheDate.ShouldBe(nextCleanup);
    }

    [Fact]
    public void Normalize_ShouldReplaceAMissingBrowserWithNone()
    {
        new BrowserSettings { Selected = null! }.Normalize().Selected.ShouldBe(string.Empty);
    }
}
