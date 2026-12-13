namespace eBRestarter.Domain.Policies;

/// <summary>
/// Intervals in days that the computer restart and the browser cleanup offer; 0 switches a schedule off.
/// </summary>
public static class ScheduleIntervalPolicy
{
    public const int DisabledIntervalDays = 0;

    // Must stay sorted ascending so ToSupported picks the smallest interval >= days.
    private static ReadOnlySpan<int> ActiveIntervalDays
    {
        get { return [1, 3, 7, 14]; }
    }

    private static int LongestIntervalDays
    {
        get { return ActiveIntervalDays[^1]; }
    }

    public static bool IsSupported(int days)
    {
        return days == DisabledIntervalDays || ActiveIntervalDays.Contains(days);
    }

    /// <summary>
    /// Returns the smallest supported interval that is not shorter than <paramref name="days"/>,
    /// capped at the longest interval. Values below 1 disable the schedule.
    /// </summary>
    public static int ToSupported(int days)
    {
        if (days <= DisabledIntervalDays)
        {
            return DisabledIntervalDays;
        }

        foreach (int intervalDays in ActiveIntervalDays)
        {
            if (days <= intervalDays)
            {
                return intervalDays;
            }
        }

        return LongestIntervalDays;
    }
}
