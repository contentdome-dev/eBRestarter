using eBRestarter.Core.Application.RestartCycle.ObjectArchetypes.DTOs;
using eBRestarter.Core.Application.RestartCycle.Ports.Inbound;
using eBRestarter.Core.Application.Settings.Ports.Inbound;
using eBRestarter.Core.Domain.Validators;

namespace eBRestarter.Core.Application.RestartCycle.BehavioralComponents.Handlers;

public sealed class RestartTaskDisplayStateHandler(
    ICacheDeletionIntervalValidator intervalValidator,
    IInboundPortSettingsStore settingsStore,
    TimeProvider timeProvider) : IInboundPortRestartTaskDisplayStateHandler
{
    private const int SecondsPerHour = 3600;

    private readonly ICacheDeletionIntervalValidator _intervalValidator = intervalValidator;
    private readonly IInboundPortSettingsStore _settingsStore = settingsStore;
    private readonly TimeProvider _timeProvider = timeProvider;

    public RestartTaskDisplayState RetrieveCurrentState()
    {
        var config = _settingsStore.Current;
        var browser = config.Browser;

        int intervalDays = browser.DeleteBrowserCacheIntervalDays;
        bool isCleanupActive = _intervalValidator.IsValidIntervalDays(intervalDays);

        DateTime? nextCleanupDate = null;
        if (isCleanupActive)
        {
            DateTime nextDate = browser.NextBrowserDeleteCacheDate;
            DateTime today = _timeProvider.GetLocalNow().Date;

            nextCleanupDate = nextDate == today ? today.AddDays(intervalDays) : nextDate;
        }

        return new RestartTaskDisplayState
        {
            Username = config.Username,
            SelectedBrowser = browser.Selected,
            RuntimeSeconds = browser.RuntimeHours * SecondsPerHour,
            PauseSeconds = browser.RuntimePauseSeconds,
            CheckBrowserAliveRoutine = browser.CheckBrowserAliveRoutine,
            IsCleanupActive = isCleanupActive,
            NextCleanupDate = nextCleanupDate,
        };
    }
}
