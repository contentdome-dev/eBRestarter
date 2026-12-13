using eBRestarter.Domain.Policies;

namespace eBRestarter.Domain.ValueObjects;

/// <summary>
/// Schedule of the automatic computer restart.
/// </summary>
public sealed record ComputerRestartSettings
{
    public const int EarliestRestartHour = 1;
    public const int LatestRestartHour = 23;

    public DateTime? NextRestartDate { get; init; }

    public int ComputerRestartIntervalDays { get; init; }

    /// <summary>
    /// Hour of the day (1-23) at which the restart takes place.
    /// </summary>
    public int RestartClockTime { get; init; } = EarliestRestartHour;

    public bool IsEnabled
    {
        get { return ComputerRestartIntervalDays > 0; }
    }

    /// <summary>
    /// Sets interval and hour and schedules the next restart <paramref name="intervalDays"/> days from today.
    /// An interval of zero or less disables the restart.
    /// </summary>
    public ComputerRestartSettings WithSchedule(int intervalDays, int restartClockTime, TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(timeProvider);

        DateTime? nextRestartDate = null;

        if (intervalDays > 0)
        {
            nextRestartDate = timeProvider.GetLocalNow().Date.AddDays(intervalDays).AddHours(restartClockTime);
        }

        return this with
        {
            ComputerRestartIntervalDays = Math.Max(intervalDays, 0),

            RestartClockTime = restartClockTime,

            NextRestartDate = nextRestartDate,
        };
    }

    public ComputerRestartSettings WithNextRestartDate(DateTime? date)
    {
        return this with { NextRestartDate = date };
    }

    /// <summary>
    /// Moves interval and hour from an edited or older file into the ranges that the options offer.
    /// </summary>
    public ComputerRestartSettings Normalize()
    {
        return this with
        {
            ComputerRestartIntervalDays = ScheduleIntervalPolicy.ToSupported(ComputerRestartIntervalDays),

            RestartClockTime = Math.Clamp(RestartClockTime, EarliestRestartHour, LatestRestartHour),
        };
    }
}
