using System.Globalization;

namespace eBRestarter.Presentation.BehavioralComponents.Helpers;

/// <summary>
/// Times as the views show them.
/// </summary>
public static class TimeDisplayHelper
{
    private const string DefaultTimeFormat = "00:00:00";
    private const string FullHourFormat = "{0:00}:00";
    private const string TimeSpanFormatPattern = @"hh\:mm\:ss";

    /// <summary>
    /// Shows a number of seconds or a <see cref="TimeSpan"/> as hh:mm:ss; whole days are not shown. Negative seconds
    /// and other values show 00:00:00.
    /// </summary>
    public static string FormatDuration(object? value)
    {
        if (value is int seconds)
        {
            TimeSpan time = TimeSpan.FromSeconds(Math.Max(seconds, 0));
            return FormatTimeSpan(time);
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
    public static string FormatFullHour(int hour) => string.Format(CultureInfo.CurrentCulture, FullHourFormat, hour);

    private static string FormatTimeSpan(TimeSpan time)
    {
        return time.ToString(TimeSpanFormatPattern);
    }
}
