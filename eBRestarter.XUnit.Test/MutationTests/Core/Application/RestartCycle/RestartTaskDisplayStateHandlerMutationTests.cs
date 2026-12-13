using Microsoft.Extensions.Time.Testing;
using Shouldly;
using eBRestarter.Application.RestartCycle.BehavioralComponents.Handlers;
using eBRestarter.Application.RestartCycle.ObjectArchetypes.DTOs;
using eBRestarter.Domain.Services;
using eBRestarter.Domain.ValueObjects;
using eBRestarter.XUnit.Test.Shared.TestDoubles;

namespace eBRestarter.XUnit.Test.MutationTests.Core.Application.RestartCycle;

[Trait("Category", "Mutation")]
public sealed class RestartTaskDisplayStateHandlerMutationTests
{
    [Fact]
    public void RetrieveCurrentState_ShouldShowTheTaskSettings()
    {
        (eBRestarter.Application.Settings.BehavioralComponents.Services.SettingsStoreService? store, InMemoryAppConfigRepository _) = InMemoryAppConfigRepository.CreateStore(new AppConfig
        {
            Username = "TestUser",
            Browser = new BrowserSettings { Selected = "Firefox", RuntimeHours = 2, RuntimePauseSeconds = 45, CheckBrowserAliveRoutine = true },
        });
        RestartTaskDisplayStateHandler sut = new(
            new BrowserCleanupScheduleService(new FakeTimeProvider(new DateTimeOffset(2027, 1, 15, 9, 0, 0, TimeSpan.Zero))),
            store);

        RestartTaskDisplayState state = sut.RetrieveCurrentState();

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
