using eBRestarter.Core.Application.Settings.Ports.Inbound;
using eBRestarter.Core.Domain.ValueObjects;

namespace eBRestarter.Core.Application.ComputerRestart.UseCases;

/// <summary>
/// Changes interval and hour of the automatic computer restart.
/// </summary>
public sealed class ScheduleComputerRestartUseCase(IInboundPortSettingsStore settingsStore, TimeProvider timeProvider)
{
    public const int EarliestRestartHour = ComputerRestartSettings.EarliestRestartHour;
    public const int LatestRestartHour = ComputerRestartSettings.LatestRestartHour;

    private readonly IInboundPortSettingsStore _settingsStore = settingsStore;
    private readonly TimeProvider _timeProvider = timeProvider;

    public ComputerRestartSettings UpdateSchedule(int intervalDays, int restartHour)
    {
        int hour = Math.Clamp(restartHour, EarliestRestartHour, LatestRestartHour);

        var config = _settingsStore.Update(current =>
            current.Computer.ComputerRestartIntervalDays == intervalDays && current.Computer.RestartClockTime == hour
                ? current
                : current with { Computer = current.Computer.WithSchedule(intervalDays, hour, _timeProvider) });

        return config.Computer;
    }
}
