using eBRestarter.Core.Application.RestartCycle.ObjectArchetypes.DTOs;
using eBRestarter.Core.Application.RestartCycle.Ports.Inbound;
using eBRestarter.Core.Application.Settings.Ports.Inbound;
using eBRestarter.Core.Domain.Services;
using eBRestarter.Core.Domain.Validators;

namespace eBRestarter.Core.Application.RestartCycle.BehavioralComponents.Handlers;

public sealed class RestartTaskDisplayStateHandler(
    IBrowserCleanupScheduleService cleanupScheduleService,
    ICacheDeletionIntervalValidator intervalValidator,
    IInboundPortSettingsStore settingsStore) : IInboundPortRestartTaskDisplayStateHandler
{
    private const int SecondsPerHour = 3600;

    private readonly IBrowserCleanupScheduleService _cleanupScheduleService = cleanupScheduleService;
    private readonly ICacheDeletionIntervalValidator _intervalValidator = intervalValidator;
    private readonly IInboundPortSettingsStore _settingsStore = settingsStore;

    public RestartTaskDisplayState RetrieveCurrentState()
    {
        var config = _settingsStore.Current;
        var browser = config.Browser;

        int intervalDays = browser.DeleteBrowserCacheIntervalDays;
        bool isCleanupActive = _intervalValidator.IsValidIntervalDays(intervalDays);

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
