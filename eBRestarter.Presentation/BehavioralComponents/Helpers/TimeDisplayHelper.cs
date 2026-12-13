using System.Globalization;

namespace eBRestarter.Presentation.BehavioralComponents.Helpers;

/// <summary>
/// Times as the views show them.
/// </summary>
public static class TimeDisplayHelper
{
    private const string DefaultTimeFormat = "00:00:00";
    private const string DurationFormat = "{0:00}:{1:00}:{2:00}";
    private const string FullHourFormat = "{0:00}:00";

    /// <summary>
    /// Shows a number of seconds or a <see cref="TimeSpan"/> as hours:minutes:seconds. The hours go on past a day,
    /// so 25 hours show 25:00:00. Negative durations and other values show 00:00:00.
    /// </summary>
    public static string FormatDuration(object? value)
    {
        if (value is int seconds)
        {
            return FormatTimeSpan(TimeSpan.FromSeconds(seconds));
        }

        if (value is TimeSpan timeSpan)
        {
            return FormatTimeSpan(timeSpan);
        }

        return DefaultTimeFormat;
    }

    /// <summary>
    /// Shows an hour of the day as a full hour, for example 03:00.
    /// </summary>
    public static string FormatFullHour(int hour)
    {
        return string.Format(CultureInfo.CurrentCulture, FullHourFormat, hour);
    }

    private static string FormatTimeSpan(TimeSpan time)
    {
        // A negative duration counts as none.
        TimeSpan duration = TimeSpan.FromTicks(Math.Max(time.Ticks, 0));

        long totalHours = (long)duration.TotalHours;

        return string.Format(CultureInfo.InvariantCulture, DurationFormat, totalHours, duration.Minutes, duration.Seconds);
    }
}
