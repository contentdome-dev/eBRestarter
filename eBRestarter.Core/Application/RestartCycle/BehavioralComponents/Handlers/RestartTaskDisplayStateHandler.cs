using eBRestarter.Application.RestartCycle.ObjectArchetypes.DTOs;
using eBRestarter.Application.RestartCycle.Ports.Inbound;
using eBRestarter.Application.Settings.Ports.Inbound;
using eBRestarter.Domain.Services;
using eBRestarter.Domain.ValueObjects;

namespace eBRestarter.Application.RestartCycle.BehavioralComponents.Handlers;

public sealed class RestartTaskDisplayStateHandler : IInboundPortRestartTaskDisplayStateHandler
{
    private const int SecondsPerHour = 3600;

    private readonly IBrowserCleanupScheduleService _cleanupScheduleService;
    private readonly IInboundPortSettingsStore _settingsStore;

    public RestartTaskDisplayStateHandler(
        IBrowserCleanupScheduleService cleanupScheduleService,
        IInboundPortSettingsStore settingsStore)
    {
        _cleanupScheduleService = cleanupScheduleService;
        _settingsStore = settingsStore;
    }

    public RestartTaskDisplayState RetrieveCurrentState()
    {
        AppConfig config = _settingsStore.Current;
        BrowserSettings browser = config.Browser;

        int intervalDays = browser.DeleteBrowserCacheIntervalDays;
        bool isCleanupActive = browser.IsCleanupEnabled;

        return new RestartTaskDisplayState
        {
            Username = config.Username,
            SelectedBrowser = browser.Selected,
            RuntimeSeconds = browser.RuntimeHours * SecondsPerHour,
            PauseSeconds = browser.RuntimePauseSeconds,
            CheckBrowserAliveRoutine = browser.CheckBrowserAliveRoutine,
            IsCleanupActive = isCleanupActive,
            NextCleanupDate = isCleanupActive ? browser.NextBrowserDeleteCacheDate : null,
            IsCleanupDue = isCleanupActive && _cleanupScheduleService.ShouldRunCleanupNow(intervalDays, browser.NextBrowserDeleteCacheDate),
        };
    }
}
