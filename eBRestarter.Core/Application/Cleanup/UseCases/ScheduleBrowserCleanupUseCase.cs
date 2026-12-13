using eBRestarter.Application.Cleanup.ObjectArchetypes.DTOs;
using eBRestarter.Application.Settings.Ports.Inbound;
using eBRestarter.Domain.Policies;
using eBRestarter.Domain.ValueObjects;

namespace eBRestarter.Application.Cleanup.UseCases;

/// <summary>
/// Changes the interval of the automatic browser cleanup and schedules the next run.
/// </summary>
public sealed class ScheduleBrowserCleanupUseCase
{
    private readonly IInboundPortSettingsStore _settingsStore;
    private readonly TimeProvider _timeProvider;

    public ScheduleBrowserCleanupUseCase(IInboundPortSettingsStore settingsStore, TimeProvider timeProvider)
    {
        _settingsStore = settingsStore;
        _timeProvider = timeProvider;
    }

    public ScheduleBrowserCleanupResponse UpdateSchedule(ScheduleBrowserCleanupRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        int intervalDays = ScheduleIntervalPolicy.IsSupported(request.IntervalDays) ? request.IntervalDays : ScheduleIntervalPolicy.DisabledIntervalDays;

        // An unchanged interval keeps the scheduled date, so a cleanup that is due is not pushed back.
        AppConfig config = _settingsStore.Update(current =>
        {
            if (current.Browser.DeleteBrowserCacheIntervalDays == intervalDays)
            {
                return current;
            }

            return current with { Browser = current.Browser.WithCleanupInterval(intervalDays, _timeProvider) };
        });

        bool isActive = config.Browser.IsCleanupEnabled;

        DateTime? nextCleanupDate = null;

        if (isActive)
        {
            nextCleanupDate = config.Browser.NextBrowserDeleteCacheDate;
        }

        return new ScheduleBrowserCleanupResponse(isActive, nextCleanupDate);
    }
}
