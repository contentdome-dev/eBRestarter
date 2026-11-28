namespace eBRestarter.Core.Domain.ValueObjects;

/// <summary>
/// Schedule of the automatic computer restart.
/// </summary>
public sealed record ComputerRestartSettings
{
    public DateTime? NextRestartDate { get; init; }

    public int ComputerRestartIntervalDays { get; init; }

    /// <summary>
    /// Hour of the day (0-23) at which the restart takes place.
    /// </summary>
    public int RestartClockTime { get; init; }

    public bool IsEnabled => ComputerRestartIntervalDays > 0;

    /// <summary>
    /// Sets interval and hour and schedules the next restart <paramref name="intervalDays"/> days from today.
    /// An interval of zero or less disables the restart.
    /// </summary>
    public ComputerRestartSettings WithSchedule(int intervalDays, int restartClockTime, TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(timeProvider);

        return this with
        {
            ComputerRestartIntervalDays = Math.Max(intervalDays, 0),
            RestartClockTime = restartClockTime,
            NextRestartDate = intervalDays > 0
                ? timeProvider.GetLocalNow().Date.AddDays(intervalDays).AddHours(restartClockTime)
                : null,
        };
    }

    public ComputerRestartSettings WithNextRestartDate(DateTime? date) => this with { NextRestartDate = date };
}
