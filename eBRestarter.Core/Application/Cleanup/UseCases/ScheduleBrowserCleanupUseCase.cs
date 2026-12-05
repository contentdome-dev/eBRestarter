using eBRestarter.Core.Application.Cleanup.ObjectArchetypes.DTOs;
using eBRestarter.Core.Application.Settings.Ports.Inbound;
using eBRestarter.Core.Domain.Policies;

namespace eBRestarter.Core.Application.Cleanup.UseCases;

/// <summary>
/// Changes the interval of the automatic browser cleanup and schedules the next run.
/// </summary>
public sealed class ScheduleBrowserCleanupUseCase(IInboundPortSettingsStore settingsStore, TimeProvider timeProvider)
{
    private readonly IInboundPortSettingsStore _settingsStore = settingsStore;
    private readonly TimeProvider _timeProvider = timeProvider;

    public ScheduleBrowserCleanupResponse UpdateSchedule(ScheduleBrowserCleanupRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        var intervalDays = ScheduleIntervalPolicy.IsSupported(request.IntervalDays)
            ? request.IntervalDays
            : ScheduleIntervalPolicy.DisabledIntervalDays;

        // An unchanged interval keeps the scheduled date, so a cleanup that is due is not pushed back.
        var config = _settingsStore.Update(current => current.Browser.DeleteBrowserCacheIntervalDays == intervalDays
            ? current
            : current with { Browser = current.Browser.WithCleanupInterval(intervalDays, _timeProvider) });

        var isActive = config.Browser.IsCleanupEnabled;

        return new ScheduleBrowserCleanupResponse(isActive, isActive ? config.Browser.NextBrowserDeleteCacheDate : null);
    }
}
