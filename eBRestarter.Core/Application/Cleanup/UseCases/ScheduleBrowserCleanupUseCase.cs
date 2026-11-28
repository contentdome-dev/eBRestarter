using eBRestarter.Core.Application.Cleanup.ObjectArchetypes.DTOs;
using eBRestarter.Core.Application.Settings.Ports.Inbound;

namespace eBRestarter.Core.Application.Cleanup.UseCases;

/// <summary>
/// Changes the interval of the automatic browser cleanup and schedules the next run.
/// </summary>
public sealed class ScheduleBrowserCleanupUseCase(IInboundPortSettingsStore settingsStore, TimeProvider timeProvider)
{
    private const int DisabledIntervalDays = 0;
    private const int IntervalBiWeeklyDays = 14;
    private const int IntervalDailyDays = 1;
    private const int IntervalThreeDays = 3;
    private const int IntervalWeeklyDays = 7;

    private readonly IInboundPortSettingsStore _settingsStore = settingsStore;
    private readonly TimeProvider _timeProvider = timeProvider;

    public ScheduleBrowserCleanupResponse UpdateSchedule(ScheduleBrowserCleanupRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        var isActive = IsIntervalAllowed(request.IntervalDays);
        var intervalDays = isActive ? request.IntervalDays : DisabledIntervalDays;

        var config = _settingsStore.Update(current => current with
        {
            Browser = current.Browser.WithCleanupInterval(intervalDays, _timeProvider),
        });

        return new ScheduleBrowserCleanupResponse(isActive, isActive ? config.Browser.NextBrowserDeleteCacheDate : null);
    }

    private static bool IsIntervalAllowed(int days) => days switch
    {
        IntervalDailyDays or IntervalThreeDays or IntervalWeeklyDays or IntervalBiWeeklyDays => true,
        _ => false
    };
}
