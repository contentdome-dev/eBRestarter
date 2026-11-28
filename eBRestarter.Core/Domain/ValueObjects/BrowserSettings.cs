namespace eBRestarter.Core.Domain.ValueObjects;

/// <summary>
/// Settings of the surf browser and its scheduled cache cleanup.
/// </summary>
public sealed record BrowserSettings
{
    public bool StartBrowserWithProgrammStart { get; init; }

    public bool CheckBrowserAliveRoutine { get; init; }

    public string Selected { get; init; } = string.Empty;

    public int RuntimeHours { get; init; } = 1;

    public int RuntimePauseSeconds { get; init; } = 20;

    public int DeleteBrowserCacheIntervalDays { get; init; }

    public DateTime NextBrowserDeleteCacheDate { get; init; }

    /// <summary>
    /// Sets the cleanup interval and schedules the next cleanup <paramref name="intervalDays"/> days from today.
    /// An interval of zero or less disables the cleanup.
    /// </summary>
    public BrowserSettings WithCleanupInterval(int intervalDays, TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(timeProvider);

        return this with
        {
            DeleteBrowserCacheIntervalDays = Math.Max(intervalDays, 0),
            NextBrowserDeleteCacheDate = intervalDays > 0
                ? timeProvider.GetLocalNow().Date.AddDays(intervalDays)
                : DateTime.MinValue,
        };
    }

    public BrowserSettings WithNextCleanupDate(DateTime date) => this with { NextBrowserDeleteCacheDate = date };
}
