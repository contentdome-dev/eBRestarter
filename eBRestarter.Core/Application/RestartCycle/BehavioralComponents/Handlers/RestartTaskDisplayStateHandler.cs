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
        BrowserSettings browserSettings = config.Browser;

        int intervalDays = browserSettings.DeleteBrowserCacheIntervalDays;
        bool isCleanupActive = browserSettings.IsCleanupEnabled;

        return new RestartTaskDisplayState
        {
            Username = config.Username,
            SelectedBrowser = browserSettings.Selected,
            RuntimeSeconds = browserSettings.RuntimeHours * SecondsPerHour,
            PauseSeconds = browserSettings.RuntimePauseSeconds,
            CheckBrowserAliveRoutine = browserSettings.CheckBrowserAliveRoutine,
            IsCleanupActive = isCleanupActive,
            NextCleanupDate = isCleanupActive ? browserSettings.NextBrowserDeleteCacheDate : null,
            IsCleanupDue = isCleanupActive && _cleanupScheduleService.ShouldRunCleanupNow(intervalDays, browserSettings.NextBrowserDeleteCacheDate),
        };
    }
}
