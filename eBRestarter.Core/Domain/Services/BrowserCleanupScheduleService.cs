namespace eBRestarter.Domain.Services;

/// <summary>
/// Domänenservice zur Überprüfung und Berechnung von Zeitfenstern für Browser-Bereinigungen.
/// </summary>
public sealed class BrowserCleanupScheduleService : IBrowserCleanupScheduleService
{
    private readonly TimeProvider _timeProvider;

    public BrowserCleanupScheduleService(TimeProvider timeProvider)
    {
        _timeProvider = timeProvider;
    }

    public bool ShouldRunCleanupNow(int deleteBrowserCacheIntervalDays, DateTime nextBrowserDeleteCacheDate)
    {
        if (deleteBrowserCacheIntervalDays <= 0)
        {
            return false;
        }

        return _timeProvider.GetLocalNow().Date >= nextBrowserDeleteCacheDate.Date;
    }

    public DateTime CalculateNextCleanupDateAfterRun(DateTime fromDate, int intervalDays)
    {
        return fromDate.AddDays(intervalDays);
    }
}

