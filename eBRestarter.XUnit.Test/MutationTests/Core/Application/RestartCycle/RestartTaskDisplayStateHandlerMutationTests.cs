using Microsoft.Extensions.Time.Testing;
using Shouldly;
using eBRestarter.Core.Application.RestartCycle.BehavioralComponents.Handlers;
using eBRestarter.Core.Application.RestartCycle.ObjectArchetypes.DTOs;
using eBRestarter.Core.Domain.Services;
using eBRestarter.Core.Domain.Validators;
using eBRestarter.Core.Domain.ValueObjects;
using eBRestarter.XUnit.Test.Shared.TestDoubles;

namespace eBRestarter.XUnit.Test.MutationTests.Core.Application.RestartCycle;

[Trait("Category", "Mutation")]
public sealed class RestartTaskDisplayStateHandlerMutationTests
{
    [Fact]
    public void RetrieveCurrentState_ShouldShowTheTaskSettings()
    {
        var (store, _) = InMemoryAppConfigRepository.CreateStore(new AppConfig
        {
            Username = "TestUser",
            Browser = new BrowserSettings { Selected = "Firefox", RuntimeHours = 2, RuntimePauseSeconds = 45, CheckBrowserAliveRoutine = true },
        });
        var sut = new RestartTaskDisplayStateHandler(
            new BrowserCleanupScheduleService(new FakeTimeProvider(new DateTimeOffset(2027, 1, 15, 9, 0, 0, TimeSpan.Zero))),
            new CacheDeletionIntervalValidator(),
            store);

        var state = sut.RetrieveCurrentState();

        state.ShouldBe(new RestartTaskDisplayState
        {
            Username = "TestUser",
            SelectedBrowser = "Firefox",
            RuntimeSeconds = 7200,
            PauseSeconds = 45,
            CheckBrowserAliveRoutine = true,
            IsCleanupActive = false,
            NextCleanupDate = null,
            IsCleanupDue = false,
        });
    }
}
