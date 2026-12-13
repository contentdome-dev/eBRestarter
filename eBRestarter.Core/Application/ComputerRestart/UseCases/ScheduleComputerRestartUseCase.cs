using eBRestarter.Application.Settings.Ports.Inbound;
using eBRestarter.Domain.ValueObjects;

namespace eBRestarter.Application.ComputerRestart.UseCases;

/// <summary>
/// Changes interval and hour of the automatic computer restart.
/// </summary>
public sealed class ScheduleComputerRestartUseCase
{
    public const int EarliestRestartHour = ComputerRestartSettings.EarliestRestartHour;
    public const int LatestRestartHour = ComputerRestartSettings.LatestRestartHour;

    private readonly IInboundPortSettingsStore _settingsStore;
    private readonly TimeProvider _timeProvider;

    public ScheduleComputerRestartUseCase(IInboundPortSettingsStore settingsStore, TimeProvider timeProvider)
    {
        _settingsStore = settingsStore;
        _timeProvider = timeProvider;
    }

    public ComputerRestartSettings UpdateSchedule(int intervalDays, int restartHour)
    {
        int hour = Math.Clamp(restartHour, EarliestRestartHour, LatestRestartHour);

        AppConfig config = _settingsStore.Update(config =>
        {
            if (config.Computer.ComputerRestartIntervalDays == intervalDays && config.Computer.RestartClockTime == hour)
            {
                return config;
            }

            return config with { Computer = config.Computer.WithSchedule(intervalDays, hour, _timeProvider) };
        });

        return config.Computer;
    }
}
