using Microsoft.Extensions.Logging;
using eBRestarter.Application.Common.Attributes;
using eBRestarter.Application.Common.ObjectArchetypes.Constants;
using eBRestarter.Application.ComputerRestart.Ports.Inbound;
using eBRestarter.Application.Platform.Ports.Outbound;
using eBRestarter.Application.Settings.ObjectArchetypes.Exceptions;
using eBRestarter.Application.Settings.Ports.Inbound;
using eBRestarter.Domain.ValueObjects;

namespace eBRestarter.Application.ComputerRestart.BehavioralComponents.Services;

public sealed partial class ComputerRestartService : IInboundPortComputerRestartService, IDisposable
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
    private CancellationTokenSource? _cts;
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


            LogSchedulerStarted(_logger);

            _cts = new CancellationTokenSource();
            _timer = new PeriodicTimer(SchedulerTimerInterval, _timeProvider);

            PeriodicTimer timer = _timer;
            CancellationToken token = _cts.Token;

            _backgroundTask = Task.Run(() => LoopAsync(timer, token));
        }
    }

    public async Task StopSchedulerAsync()
    {
        CancellationTokenSource? cts;
        Task? backgroundTask;
        PeriodicTimer? timer;

        lock (_syncLock)
        {
            if (_backgroundTask is null)
            {
                return;
            }


            cts = _cts;
            backgroundTask = _backgroundTask;
            timer = _timer;

            _cts = null;
            _backgroundTask = null;
            _timer = null;
        }

        CancellationToken cancellationToken = cts?.Token ?? CancellationToken.None;

        if (cts is not null)
        {
            await cts.CancelAsync().ConfigureAwait(false);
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
                LogSchedulerTaskCancelled(_logger);
            }
            finally
            {
                cts?.Dispose();
            }
        }
        else
        {
            cts?.Dispose();
        }

        LogSchedulerStopped(_logger);
    }

    public void Dispose()
    {
        lock (_syncLock)
        {
            if (_disposed)
                return;

            _disposed = true;

            _cts?.Cancel();
            _cts?.Dispose();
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
            LogSchedulerLoopCancelled(_logger);
        }
        catch (Exception ex)
        {
            LogSchedulerLoopFaulted(_logger, ex);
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
        catch (Exception ex)
        {
            _consecutiveFailedChecks++;

            // The same failure at every tick would flood the log, so only the first one of a series is an error.
            if (_consecutiveFailedChecks == 1)
            {
                LogRestartCheckFailed(_logger, ex);
            }
            else if (_logger.IsEnabled(LogLevel.Debug))
            {
                LogRestartCheckFailedAgain(_logger, _consecutiveFailedChecks, ex.Message);
            }
        }
    }

    private async Task CheckAndExecuteRestartAsync()
    {
        ComputerRestartSettings schedule = _settingsStore.Current.Computer;

        if (schedule.NextRestartDate is null || !schedule.IsEnabled)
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
            LogRestartSlotMissed(_logger, targetDateTime);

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
            LogNextRestartDateSaveFailed(_logger, exception);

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
        LogRestartSequenceInitiated(_logger);

        try
        {
            LogClosingApplications(_logger);

            await _processService.CloseAllOpenProgramsAsync(ProcessCloseTimeoutMilliseconds).ConfigureAwait(false);

            LogDispatchingReboot(_logger);

            if (!_processService.ShutdownComputer())
            {
                LogRebootNotAccepted(_logger);

                return;
            }

            _applicationLifetime.ExitApplication(ApplicationExitSuccessCode);
        }
        catch (Exception ex)
        {
            LogRestartSequenceFatalFault(_logger, ex);
        }
    }

    [LoggerMessage(
        EventId = LogEventIds.RestarterCycle.RestartSchedulerStarted,
        Level = LogLevel.Information,
        Message = "Computer Restart Scheduler started.")]
    private static partial void LogSchedulerStarted(ILogger logger);

    [LoggerMessage(
        EventId = LogEventIds.RestarterCycle.RestartSchedulerTaskCancelled,
        Level = LogLevel.Debug,
        Message = "Restart scheduler background task was cancelled during shutdown.")]
    private static partial void LogSchedulerTaskCancelled(ILogger logger);

    [LoggerMessage(
        EventId = LogEventIds.RestarterCycle.RestartSchedulerStopped,
        Level = LogLevel.Information,
        Message = "Computer Restart Scheduler stopped.")]
    private static partial void LogSchedulerStopped(ILogger logger);

    [LoggerMessage(
        EventId = LogEventIds.RestarterCycle.RestartSchedulerLoopCancelled,
        Level = LogLevel.Debug,
        Message = "Restart scheduler loop was requested to terminate.")]
    private static partial void LogSchedulerLoopCancelled(ILogger logger);

    [LoggerMessage(
        EventId = LogEventIds.RestarterCycle.RestartSchedulerLoopFaulted,
        Level = LogLevel.Error,
        Message = "An unhandled fault occurred within the restart scheduler loop runtime.")]
    private static partial void LogSchedulerLoopFaulted(ILogger logger, Exception exception);

    [LoggerMessage(
        EventId = LogEventIds.RestarterCycle.RestartCheckFailed,
        Level = LogLevel.Error,
        Message = "Checking the computer restart schedule failed; the scheduler checks again at the next tick.")]
    private static partial void LogRestartCheckFailed(ILogger logger, Exception exception);

    [LoggerMessage(
        EventId = LogEventIds.RestarterCycle.RestartCheckFailedRepeated,
        Level = LogLevel.Debug,
        Message = "Checking the computer restart schedule failed again ({FailedChecks} times in a row): {Reason}")]
    private static partial void LogRestartCheckFailedAgain(ILogger logger, int failedChecks, string reason);

    [LoggerMessage(
        EventId = LogEventIds.RestarterCycle.RestartSlotMissed,
        Level = LogLevel.Warning,
        Message = "Missed the targeted automated computer restart slot scheduled at {Target}. Recalculating new target execution window...")]
    private static partial void LogRestartSlotMissed(ILogger logger, DateTime target);

    [LoggerMessage(
        EventId = LogEventIds.RestarterCycle.RestartNextDateSaveFailed,
        Level = LogLevel.Error,
        Message = "The date of the next computer restart could not be saved; this restart is skipped so that the computer does not restart again right after it.")]
    private static partial void LogNextRestartDateSaveFailed(ILogger logger, Exception exception);

    [LoggerMessage(
        EventId = LogEventIds.RestarterCycle.RestartSequenceInitiated,
        Level = LogLevel.Warning,
        Message = "Initiating automated computer system hardware restart sequence...")]
    private static partial void LogRestartSequenceInitiated(ILogger logger);

    [LoggerMessage(
        EventId = LogEventIds.RestarterCycle.RestartClosingApplications,
        Level = LogLevel.Information,
        Message = "Requesting graceful closure across all active desktop applications windows...")]
    private static partial void LogClosingApplications(ILogger logger);

    [LoggerMessage(
        EventId = LogEventIds.RestarterCycle.RestartDispatchingReboot,
        Level = LogLevel.Information,
        Message = "Dispatching system level hardware reboot instruction sets...")]
    private static partial void LogDispatchingReboot(ILogger logger);

    [LoggerMessage(
        EventId = LogEventIds.RestarterCycle.RestartRebootNotAccepted,
        Level = LogLevel.Error,
        Message = "Windows did not accept the restart; eBRestarter keeps running.")]
    private static partial void LogRebootNotAccepted(ILogger logger);

    [LoggerMessage(
        EventId = LogEventIds.RestarterCycle.RestartSequenceFailed,
        Level = LogLevel.Critical,
        Message = "A fatal fault aborted the smooth processing execution tracking tasks during the machine reboot phase sequence.")]
    private static partial void LogRestartSequenceFatalFault(ILogger logger, Exception exception);
}
