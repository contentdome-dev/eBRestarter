using Microsoft.Extensions.Logging;
using eBRestarter.Application.Common.Attributes;
using eBRestarter.Application.ComputerRestart.BehavioralComponents.Extensions;
using eBRestarter.Application.ComputerRestart.Ports.Inbound;
using eBRestarter.Application.Platform.Ports.Outbound;
using eBRestarter.Application.Settings.ObjectArchetypes.Exceptions;
using eBRestarter.Application.Settings.Ports.Inbound;
using eBRestarter.Domain.ValueObjects;

namespace eBRestarter.Application.ComputerRestart.BehavioralComponents.Services;

public sealed class ComputerRestartService : IInboundPortComputerRestartService, IDisposable
{
    private const int ApplicationExitSuccessCode = 0;
    private const int MissedSlotToleranceMinutes = 5;
    private const int ProcessCloseTimeoutMilliseconds = 30000;
    private static readonly TimeSpan SchedulerTimerInterval = TimeSpan.FromSeconds(30);

    private readonly IOutboundPortApplicationLifetime _applicationLifetime;
    private readonly IInboundPortSettingsStore _settingsStore;
    private readonly ILogger<ComputerRestartService> _logger;
    private readonly IOutboundPortOsProcessControl _processService;
    private readonly TimeProvider _timeProvider;

    private int _consecutiveFailedChecks;
    private bool _disposed;

    private Task? _backgroundTask;
    private CancellationTokenSource? _cancellationTokenSource;
    private readonly Lock _syncLock = new();
    private PeriodicTimer? _timer;

    public ComputerRestartService(
        IOutboundPortApplicationLifetime applicationLifetime,
        IInboundPortSettingsStore settingsStore,
        ILogger<ComputerRestartService> logger,
        IOutboundPortOsProcessControl processService,
        TimeProvider timeProvider)
    {
        _applicationLifetime = applicationLifetime;
        _settingsStore = settingsStore;
        _logger = logger;
        _processService = processService;
        _timeProvider = timeProvider;
    }


    public void StartScheduler()
    {
        lock (_syncLock)
        {
            if (_backgroundTask is not null)
            {
                return;
            }


            _logger.LogSchedulerStarted();

            _cancellationTokenSource = new CancellationTokenSource();
            _timer = new PeriodicTimer(SchedulerTimerInterval, _timeProvider);

            PeriodicTimer timer = _timer;
            CancellationToken token = _cancellationTokenSource.Token;

            _backgroundTask = Task.Run(() => LoopAsync(timer, token));
        }
    }

    public async Task StopSchedulerAsync()
    {
        CancellationTokenSource? cancellationTokenSource;
        Task? backgroundTask;
        PeriodicTimer? timer;

        lock (_syncLock)
        {
            if (_backgroundTask is null)
            {
                return;
            }


            cancellationTokenSource = _cancellationTokenSource;
            backgroundTask = _backgroundTask;
            timer = _timer;

            _cancellationTokenSource = null;
            _backgroundTask = null;
            _timer = null;
        }

        CancellationToken cancellationToken = cancellationTokenSource?.Token ?? CancellationToken.None;

        if (cancellationTokenSource is not null)
        {
            await cancellationTokenSource.CancelAsync().ConfigureAwait(false);
        }

        timer?.Dispose();

        if (backgroundTask is not null)
        {
            try
            {
                await backgroundTask.ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                _logger.LogSchedulerTaskCancelled();
            }
            finally
            {
                cancellationTokenSource?.Dispose();
            }
        }
        else
        {
            cancellationTokenSource?.Dispose();
        }

        _logger.LogSchedulerStopped();
    }

    public void Dispose()
    {
        lock (_syncLock)
        {
            if (_disposed)
                return;

            _disposed = true;

            _cancellationTokenSource?.Cancel();
            _cancellationTokenSource?.Dispose();
            _timer?.Dispose();
        }
    }

    [ExceptionBoundary(ExceptionBoundaryKind.BackgroundLoop, Justification = "Top-level boundary for the periodic computer restart scheduler loop.")]
    private async Task LoopAsync(PeriodicTimer timer, CancellationToken cancellationToken)
    {
        try
        {
            while (await timer.WaitForNextTickAsync(cancellationToken).ConfigureAwait(false))
            {
                await CheckOnceAsync().ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            _logger.LogSchedulerLoopCancelled();
        }
        catch (Exception exception)
        {
            _logger.LogSchedulerLoopFaulted(exception);
        }
    }

    [ExceptionBoundary(ExceptionBoundaryKind.DegradationBoundary, Justification = "One failed check, such as a locked configuration file, must not stop the scheduler; it checks again at the next tick.")]
    private async Task CheckOnceAsync()
    {
        try
        {
            await CheckAndExecuteRestartAsync().ConfigureAwait(false);

            _consecutiveFailedChecks = 0;
        }
        catch (Exception exception)
        {
            _consecutiveFailedChecks++;

            // The same failure at every tick would flood the log, so only the first one of a series is an error.
            if (_consecutiveFailedChecks == 1)
            {
                _logger.LogRestartCheckFailed(exception);
            }
            else if (_logger.IsEnabled(LogLevel.Debug))
            {
                _logger.LogRestartCheckFailedAgain(_consecutiveFailedChecks, exception.Message);
            }
        }
    }

    private async Task CheckAndExecuteRestartAsync()
    {
        ComputerRestartSettings schedule = _settingsStore.Current.Computer;

        if (schedule.NextRestartDate is null || schedule.IsEnabled is false)
        {
            return;
        }

        DateTimeOffset now = _timeProvider.GetLocalNow();
        DateTime targetDateTime = schedule.NextRestartDate.Value.Date.AddHours(schedule.RestartClockTime);

        if (now < targetDateTime)
        {
            return;
        }

        DateTime today = now.Date;

        if (now > targetDateTime.AddMinutes(MissedSlotToleranceMinutes))
        {
            _logger.LogRestartSlotMissed(targetDateTime);

            DateTime targetDay = today;

            if (now.Hour >= schedule.RestartClockTime)
            {
                targetDay = today.AddDays(schedule.ComputerRestartIntervalDays);
            }

            DateTime newTargetDate = targetDay.AddHours(schedule.RestartClockTime);

            SetNextRestartDate(newTargetDate);

            return;
        }

        // Within the restart window. The hour of "now" is not compared: on the day the clocks go forward, a restart at
        // 2 o'clock falls into the hour after 3 o'clock.
        // Schedule the following restart before rebooting, so the schedule is correct after the reboot.
        try
        {
            SetNextRestartDate(today.AddDays(schedule.ComputerRestartIntervalDays).AddHours(schedule.RestartClockTime));
        }
        catch (SettingsNotSavedException exception)
        {
            // After the restart the old date would be read again and, within the tolerance, restart the computer once more.
            _logger.LogNextRestartDateSaveFailed(exception);

            return;
        }

        await ExecuteRestartSequenceAsync().ConfigureAwait(false);
    }

    private void SetNextRestartDate(DateTime nextRestartDate)
    {
        _settingsStore.Update(config => config with { Computer = config.Computer.WithNextRestartDate(nextRestartDate) });
    }

    [ExceptionBoundary(ExceptionBoundaryKind.BackgroundLoop, Justification = "Terminal boundary for the computer shutdown and hardware reboot sequence.")]
    private async Task ExecuteRestartSequenceAsync()
    {
        _logger.LogRestartSequenceInitiated();

        try
        {
            _logger.LogClosingApplications();

            await _processService.CloseAllOpenProgramsAsync(ProcessCloseTimeoutMilliseconds).ConfigureAwait(false);

            _logger.LogDispatchingReboot();

            if (_processService.ShutdownComputer() is false)
            {
                _logger.LogRebootNotAccepted();

                return;
            }

            _applicationLifetime.ExitApplication(ApplicationExitSuccessCode);
        }
        catch (Exception exception)
        {
            _logger.LogRestartSequenceFatalFault(exception);
        }
    }
}
