using Microsoft.Extensions.Time.Testing;
using Shouldly;
using eBRestarter.Core.Application.Cleanup.UseCases;
using eBRestarter.Core.Domain.ValueObjects;
using eBRestarter.XUnit.Test.Shared.TestDoubles;

namespace eBRestarter.XUnit.Test.UnitTests.Core.Application.UseCases;

[Trait("Category", "Unit")]
public class InitializeBrowserCleanupUseCaseTests
{
    private static readonly DateTime Today = new(2026, 11, 28, 0, 0, 0, DateTimeKind.Unspecified);

    private readonly FakeTimeProvider _timeProvider = new(new DateTimeOffset(2026, 11, 28, 9, 30, 0, TimeSpan.Zero));

    [Fact]
    public void Execute_WhenNextCleanupIsToday_RollsForwardByTheInterval()
    {
        _timeProvider.SetLocalTimeZone(TimeZoneInfo.Utc);
        var (store, repository) = InMemoryAppConfigRepository.CreateStore(new AppConfig
        {
            Browser = new BrowserSettings { DeleteBrowserCacheIntervalDays = 7, NextBrowserDeleteCacheDate = Today },
        });

        new InitializeBrowserCleanupUseCase(store, _timeProvider).Execute();

        repository.Stored.Browser.NextBrowserDeleteCacheDate.ShouldBe(Today.AddDays(7));
    }

    [Fact]
    public void Execute_WhenNextCleanupIsNotToday_DoesNotWrite()
    {
        _timeProvider.SetLocalTimeZone(TimeZoneInfo.Utc);
        var (store, repository) = InMemoryAppConfigRepository.CreateStore(new AppConfig
        {
            Browser = new BrowserSettings { DeleteBrowserCacheIntervalDays = 7, NextBrowserDeleteCacheDate = Today.AddDays(3) },
        });

        new InitializeBrowserCleanupUseCase(store, _timeProvider).Execute();

        repository.SaveCount.ShouldBe(0);
    }
}
