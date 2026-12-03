using Microsoft.Extensions.Time.Testing;
using Shouldly;
using eBRestarter.Core.Domain.ValueObjects;

namespace eBRestarter.XUnit.Test.MutationTests.Core.Domain;

[Trait("Category", "Mutation")]
public sealed class BrowserSettingsMutationTests
{
    private readonly FakeTimeProvider _timeProvider = new(new DateTimeOffset(2027, 1, 15, 18, 0, 0, TimeSpan.Zero));

    [Fact]
    public void Constructor_ShouldSelectNoBrowserAndNoCleanup()
    {
        var settings = new BrowserSettings();

        settings.Selected.ShouldBe(string.Empty);
        settings.RuntimeHours.ShouldBe(1);
        settings.RuntimePauseSeconds.ShouldBe(20);
        settings.DeleteBrowserCacheIntervalDays.ShouldBe(0);
    }

    [Fact]
    public void WithCleanupInterval_ShouldScheduleTheCleanupIntervalDaysFromToday()
    {
        var settings = new BrowserSettings().WithCleanupInterval(7, _timeProvider);

        settings.DeleteBrowserCacheIntervalDays.ShouldBe(7);
        settings.NextBrowserDeleteCacheDate.ShouldBe(new DateTime(2027, 1, 22));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-2)]
    public void WithCleanupInterval_ShouldDisableTheCleanup_WhenTheIntervalIsNotPositive(int intervalDays)
    {
        var settings = new BrowserSettings { NextBrowserDeleteCacheDate = new DateTime(2027, 1, 20) }
            .WithCleanupInterval(intervalDays, _timeProvider);

        settings.DeleteBrowserCacheIntervalDays.ShouldBe(0);
        settings.NextBrowserDeleteCacheDate.ShouldBe(DateTime.MinValue);
    }

    [Fact]
    public void WithCleanupInterval_ShouldThrow_WhenTheTimeProviderIsMissing()
    {
        Should.Throw<ArgumentNullException>(() => new BrowserSettings().WithCleanupInterval(7, null!));
    }
}
