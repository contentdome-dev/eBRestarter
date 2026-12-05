namespace eBRestarter.Core.Domain.Policies;

/// <summary>
/// Intervals in days that the computer restart and the browser cleanup offer; 0 switches a schedule off.
/// </summary>
public static class ScheduleIntervalPolicy
{
    public const int DisabledIntervalDays = 0;

    private static readonly int[] SupportedIntervalDays = [DisabledIntervalDays, 1, 3, 7, 14];

    public static bool IsSupported(int days) => Array.IndexOf(SupportedIntervalDays, days) >= 0;

    /// <summary>
    /// Returns the smallest supported interval that is not shorter than <paramref name="days"/>, at most the longest one.
    /// Values from edited or older files therefore never make a schedule run more often than stored; values below 1 switch it off,
    /// because the list is sorted and starts with <see cref="DisabledIntervalDays"/>.
    /// </summary>
    public static int ToSupported(int days)
    {
        int index = Array.FindIndex(SupportedIntervalDays, supportedDays => supportedDays >= days);

        return index >= 0 ? SupportedIntervalDays[index] : SupportedIntervalDays[^1];
    }
}
