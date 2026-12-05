using Microsoft.Extensions.Time.Testing;
using Shouldly;
using eBRestarter.Core.Application.Cleanup.ObjectArchetypes.DTOs;
using eBRestarter.Core.Application.Cleanup.UseCases;
using eBRestarter.Core.Domain.ValueObjects;
using eBRestarter.XUnit.Test.Shared.TestDoubles;

namespace eBRestarter.XUnit.Test.MutationTests.Core.Application.Cleanup;

[Trait("Category", "Mutation")]
public sealed class ScheduleBrowserCleanupUseCaseMutationTests
{
    [Fact]
    public void UpdateSchedule_ShouldThrowWithoutChangingTheSettings_WhenTheRequestIsMissing()
    {
        var (store, repository) = InMemoryAppConfigRepository.CreateStore();
        var sut = new ScheduleBrowserCleanupUseCase(store, new FakeTimeProvider());

        Should.Throw<ArgumentNullException>(() => sut.UpdateSchedule(null!));

        repository.SaveCount.ShouldBe(0);
    }

    [Theory]
    [InlineData(1, true)]
    [InlineData(3, true)]
    [InlineData(7, true)]
    [InlineData(14, true)]
    [InlineData(0, false)]
    [InlineData(5, false)]
    public void UpdateSchedule_ShouldOnlyActivateTheOfferedIntervals(int intervalDays, bool expectedActive)
    {
        var (store, _) = InMemoryAppConfigRepository.CreateStore();
        var sut = new ScheduleBrowserCleanupUseCase(store, new FakeTimeProvider(new DateTimeOffset(2027, 1, 15, 8, 0, 0, TimeSpan.Zero)));

        var response = sut.UpdateSchedule(new ScheduleBrowserCleanupRequest(intervalDays));

        response.IsActive.ShouldBe(expectedActive);
        response.NextDate.ShouldBe(expectedActive ? new DateTime(2027, 1, 15).AddDays(intervalDays) : null);
        store.Current.Browser.DeleteBrowserCacheIntervalDays.ShouldBe(expectedActive ? intervalDays : 0);
    }

    [Fact]
    public void UpdateSchedule_ShouldKeepADueCleanup_WhenTheIntervalDoesNotChange()
    {
        var dueDate = new DateTime(2027, 1, 10);
        var (store, repository) = InMemoryAppConfigRepository.CreateStore(new AppConfig
        {
            Browser = new BrowserSettings { DeleteBrowserCacheIntervalDays = 7, NextBrowserDeleteCacheDate = dueDate },
        });
        var sut = new ScheduleBrowserCleanupUseCase(store, new FakeTimeProvider(new DateTimeOffset(2027, 1, 15, 8, 0, 0, TimeSpan.Zero)));

        var response = sut.UpdateSchedule(new ScheduleBrowserCleanupRequest(7));

        response.IsActive.ShouldBeTrue();
        response.NextDate.ShouldBe(dueDate);
        store.Current.Browser.NextBrowserDeleteCacheDate.ShouldBe(dueDate);
        repository.SaveCount.ShouldBe(0);
    }

    [Fact]
    public void UpdateSchedule_ShouldReportTheCleanupAsInactive_WhenItStaysSwitchedOff()
    {
        var (store, repository) = InMemoryAppConfigRepository.CreateStore();
        var sut = new ScheduleBrowserCleanupUseCase(store, new FakeTimeProvider());

        var response = sut.UpdateSchedule(new ScheduleBrowserCleanupRequest(2));

        response.IsActive.ShouldBeFalse();
        response.NextDate.ShouldBeNull();
        repository.SaveCount.ShouldBe(0);
    }
}
