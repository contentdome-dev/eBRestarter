using Microsoft.Extensions.Time.Testing;
using Shouldly;
using eBRestarter.Core.Application.RestartCycle.BehavioralComponents.Handlers;
using eBRestarter.Core.Application.RestartCycle.ObjectArchetypes.DTOs;
using eBRestarter.Core.Domain.Services;
using eBRestarter.Core.Domain.Validators;
using eBRestarter.Core.Domain.ValueObjects;
using eBRestarter.XUnit.Test.Shared.TestDoubles;

namespace eBRestarter.XUnit.Test.UnitTests.Core.Application.Handlers;

[Trait("Category", "Unit")]
public sealed class RestartTaskDisplayStateHandlerTests
{
    private static readonly DateTime Today = new(2026, 11, 28, 0, 0, 0, DateTimeKind.Unspecified);

    private readonly FakeTimeProvider _timeProvider = new(new DateTimeOffset(2026, 11, 28, 9, 30, 0, TimeSpan.Zero));

    private RestartTaskDisplayState RetrieveState(int intervalDays, DateTime nextCleanup)
    {
        var (store, _) = InMemoryAppConfigRepository.CreateStore(new AppConfig
        {
            Browser = new BrowserSettings { DeleteBrowserCacheIntervalDays = intervalDays, NextBrowserDeleteCacheDate = nextCleanup },
        });

        return new RestartTaskDisplayStateHandler(
            new BrowserCleanupScheduleService(_timeProvider),
            new CacheDeletionIntervalValidator(),
            store).RetrieveCurrentState();
    }

    [Theory]
    [InlineData(-8, true)]
    [InlineData(0, true)]
    [InlineData(1, false)]
    public void NextCleanup_ShouldBeDue_FromThePlannedDayOn(int daysFromToday, bool expectedDue)
    {
        var plannedDay = Today.AddDays(daysFromToday);

        var state = RetrieveState(intervalDays: 7, plannedDay);

        state.IsCleanupActive.ShouldBeTrue();
        state.IsCleanupDue.ShouldBe(expectedDue);
        state.NextCleanupDate.ShouldBe(plannedDay);
    }

    [Fact]
    public void NextCleanup_ShouldBeEmpty_WhenTheCleanupIsDisabled()
    {
        var state = RetrieveState(intervalDays: 0, DateTime.MinValue);

        state.IsCleanupActive.ShouldBeFalse();
        state.IsCleanupDue.ShouldBeFalse();
        state.NextCleanupDate.ShouldBeNull();
    }
}
