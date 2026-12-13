using Microsoft.Extensions.Time.Testing;
using Shouldly;
using eBRestarter.Application.RestartCycle.BehavioralComponents.Handlers;
using eBRestarter.Application.RestartCycle.ObjectArchetypes.DTOs;
using eBRestarter.Domain.Services;
using eBRestarter.Domain.ValueObjects;
using eBRestarter.XUnit.Test.Shared.TestDoubles;

namespace eBRestarter.XUnit.Test.UnitTests.Core.Application.Handlers;

[Trait("Category", "Unit")]
public sealed class RestartTaskDisplayStateHandlerTests
{
    private static readonly DateTime Today = new(2026, 11, 28, 0, 0, 0, DateTimeKind.Unspecified);

    private readonly FakeTimeProvider _timeProvider = new(new DateTimeOffset(2026, 11, 28, 9, 30, 0, TimeSpan.Zero));

    private RestartTaskDisplayState RetrieveState(int intervalDays, DateTime nextCleanup)
    {
        (eBRestarter.Application.Settings.BehavioralComponents.Services.SettingsStoreService? store, InMemoryAppConfigRepository _) = InMemoryAppConfigRepository.CreateStore(new AppConfig
        {
            Browser = new BrowserSettings { DeleteBrowserCacheIntervalDays = intervalDays, NextBrowserDeleteCacheDate = nextCleanup },
        });

        return new RestartTaskDisplayStateHandler(
            new BrowserCleanupScheduleService(_timeProvider),
            store).RetrieveCurrentState();
    }

    [Theory]
    [InlineData(-8, true)]
    [InlineData(0, true)]
    [InlineData(1, false)]
    public void NextCleanup_ShouldBeDue_FromThePlannedDayOn(int daysFromToday, bool expectedDue)
    {
        DateTime plannedDay = Today.AddDays(daysFromToday);

        RestartTaskDisplayState state = RetrieveState(intervalDays: 7, plannedDay);

        state.IsCleanupActive.ShouldBeTrue();
        state.IsCleanupDue.ShouldBe(expectedDue);
        state.NextCleanupDate.ShouldBe(plannedDay);
    }

    [Fact]
    public void NextCleanup_ShouldBeEmpty_WhenTheCleanupIsDisabled()
    {
        RestartTaskDisplayState state = RetrieveState(intervalDays: 0, DateTime.MinValue);

        state.IsCleanupActive.ShouldBeFalse();
        state.IsCleanupDue.ShouldBeFalse();
        state.NextCleanupDate.ShouldBeNull();
    }
}
