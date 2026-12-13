using eBRestarter.Domain.Policies;

namespace eBRestarter.Domain.ValueObjects;

/// <summary>
/// Settings of the surf browser and its scheduled cache cleanup.
/// </summary>
public sealed record BrowserSettings
{
    public const int MinimumRuntimeHours = 1;
    public const int MaximumRuntimeHours = 12;
    public const int MinimumPauseSeconds = 20;
    public const int MaximumPauseSeconds = 60;

    public bool StartBrowserWithProgrammStart { get; init; }

    public bool CheckBrowserAliveRoutine { get; init; }

    public string Selected { get; init; } = string.Empty;

    public int RuntimeHours { get; init; } = 1;

    public int RuntimePauseSeconds { get; init; } = 20;

    public int DeleteBrowserCacheIntervalDays { get; init; }

    public DateTime NextBrowserDeleteCacheDate { get; init; }

    public bool IsCleanupEnabled
    {
        get { return DeleteBrowserCacheIntervalDays > 0; }
    }

    /// <summary>
    /// Sets the cleanup interval and schedules the next cleanup <paramref name="intervalDays"/> days from today.
    /// An interval of zero or less disables the cleanup.
    /// </summary>
    public BrowserSettings WithCleanupInterval(int intervalDays, TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(timeProvider);

        DateTime nextCleanupDate = DateTime.MinValue;

        if (intervalDays > 0)
        {
            nextCleanupDate = timeProvider.GetLocalNow().Date.AddDays(intervalDays);
        }

        return this with
        {
            DeleteBrowserCacheIntervalDays = Math.Max(intervalDays, 0),

            NextBrowserDeleteCacheDate = nextCleanupDate,
        };
    }

    public BrowserSettings WithNextCleanupDate(DateTime date)
    {
        return this with { NextBrowserDeleteCacheDate = date };
    }

    /// <summary>
    /// Moves the values of an edited or older file into the ranges that the options offer.
    /// </summary>
    public BrowserSettings Normalize()
    {
        return this with
        {
            Selected = Selected ?? string.Empty,

            RuntimeHours = Math.Clamp(RuntimeHours, MinimumRuntimeHours, MaximumRuntimeHours),

            RuntimePauseSeconds = Math.Clamp(RuntimePauseSeconds, MinimumPauseSeconds, MaximumPauseSeconds),

            DeleteBrowserCacheIntervalDays = ScheduleIntervalPolicy.ToSupported(DeleteBrowserCacheIntervalDays),
        };
    }
}
