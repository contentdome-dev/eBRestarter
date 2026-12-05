using System;
using System.Threading;
using System.Threading.Tasks;
using eBRestarter.Core.Application.Common.Attributes;
using eBRestarter.Core.Application.Common.ObjectArchetypes.Constants;
using eBRestarter.Core.Application.Common.Ports.Outbound;
using eBRestarter.Core.Application.ComputerRestart.Ports.Inbound;
using eBRestarter.Core.Application.Platform.Ports.Outbound;
using eBRestarter.Core.Application.Settings.ObjectArchetypes.Exceptions;
using eBRestarter.Core.Application.Settings.Ports.Inbound;

namespace eBRestarter.Core.Application.ComputerRestart.BehavioralComponents.Services;

public sealed class ComputerRestartService(
    IOutboundPortApplicationLifetime applicationLifetime,
    IInboundPortSettingsStore settingsStore,
    IOutboundPortApplicationLogger<ComputerRestartService> logger,
    IOutboundPortOsProcessControl processService,
    TimeProvider timeProvider) : IInboundPortComputerRestartService, IDisposable
{
    private const int ApplicationExitSuccessCode = 0;
    private const int MissedSlotToleranceMinutes = 5;
    private const int ProcessCloseTimeoutMilliseconds = 30000;
    private static readonly TimeSpan SchedulerTimerInterval = TimeSpan.FromSeconds(30);

    private readonly IOutboundPortApplicationLifetime _applicationLifetime = applicationLifetime;
    private readonly IInboundPortSettingsStore _settingsStore = settingsStore;
    private readonly IOutboundPortApplicationLogger<ComputerRestartService> _logger = logger;
    private readonly IOutboundPortOsProcessControl _processService = processService;
    private readonly TimeProvider _timeProvider = timeProvider;

    private int _consecutiveFailedChecks;
    private bool _disposed;

    private Task? _backgroundTask;
    private CancellationTokenSource? _cts;
    private readonly Lock _syncLock = new();
    private PeriodicTimer? _timer;


    public void StartScheduler()
    {
        lock (_syncLock)
        {
            if (_backgroundTask is not null)
                return;

            _logger.LogInformation(LogEventIds.RestarterCycle.RestartSchedulerStarted, "Computer Restart Scheduler started.");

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
                return;

            cts = _cts;
            backgroundTask = _backgroundTask;
            timer = _timer;

            _cts = null;
            _backgroundTask = null;
            _timer = null;
        }

        var cancellationToken = cts?.Token ?? CancellationToken.None;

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
                _logger.LogDebug(
                    LogEventIds.RestarterCycle.RestartSchedulerStopped,
                    "Restart scheduler background task was cancelled during shutdown.");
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

        _logger.LogInformation(LogEventIds.RestarterCycle.RestartSchedulerStopped, "Computer Restart Scheduler stopped.");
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
            _logger.LogDebug(
                LogEventIds.RestarterCycle.RestartSchedulerStopped,
                "Restart scheduler loop was requested to terminate.");
        }
        catch (Exception ex)
        {
            _logger.LogError(
                LogEventIds.RestarterCycle.RestartSchedulerLoopFaulted,
                ex,
                "An unhandled fault occurred within the restart scheduler loop runtime.");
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
                _logger.LogError(
                    LogEventIds.RestarterCycle.RestartCheckFailed,
                    ex,
                    "Checking the computer restart schedule failed; the scheduler checks again at the next tick.");
            }
            else
            {
                _logger.LogDebug(
                    LogEventIds.RestarterCycle.RestartCheckFailed,
                    "Checking the computer restart schedule failed again ({FailedChecks} times in a row): {Reason}",
                    _consecutiveFailedChecks,
                    ex.Message);
            }
        }
    }

    private async Task CheckAndExecuteRestartAsync()
    {
        var schedule = _settingsStore.Current.Computer;

        if (schedule.NextRestartDate is null || !schedule.IsEnabled)
            return;

        var now = _timeProvider.GetLocalNow();
        var targetDateTime = schedule.NextRestartDate.Value.Date.AddHours(schedule.RestartClockTime);

        if (now < targetDateTime)
            return;

        var today = now.Date;

        if (now > targetDateTime.AddMinutes(MissedSlotToleranceMinutes))
        {
            _logger.LogWarning(
                LogEventIds.RestarterCycle.RestartSlotMissed,
                "Missed the targeted automated computer restart slot scheduled at {Target}. Recalculating new target execution window...",
                targetDateTime);

            DateTime newTargetDate = now.Hour >= schedule.RestartClockTime
                ? today.AddDays(schedule.ComputerRestartIntervalDays).AddHours(schedule.RestartClockTime)
                : today.AddHours(schedule.RestartClockTime);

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
            _logger.LogError(
                LogEventIds.RestarterCycle.RestartSequenceFailed,
                exception,
                "The date of the next computer restart could not be saved; this restart is skipped so that the computer does not restart again right after it.");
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
        _logger.LogWarning(
            LogEventIds.RestarterCycle.RestartSequenceInitiated,
            "Initiating automated computer system hardware restart sequence...");

        try
        {
            _logger.LogInformation(
                LogEventIds.RestarterCycle.RestartClosingApplications,
                "Requesting graceful closure across all active desktop applications windows...");
            await _processService.CloseAllOpenProgramsAsync(ProcessCloseTimeoutMilliseconds).ConfigureAwait(false);

            _logger.LogInformation(
                LogEventIds.RestarterCycle.RestartDispatchingReboot,
                "Dispatching system level hardware reboot instruction sets...");
            if (!_processService.ShutdownComputer())
            {
                _logger.LogError(
                    LogEventIds.RestarterCycle.RestartRebootNotAccepted,
                    null,
                    "Windows did not accept the restart; eBRestarter keeps running.");
                return;
            }

            _applicationLifetime.ExitApplication(ApplicationExitSuccessCode);
        }
        catch (Exception ex)
        {
            _logger.LogCritical(
                LogEventIds.RestarterCycle.RestartSequenceFailed,
                ex,
                "A fatal fault aborted the smooth processing execution tracking tasks during the machine reboot phase sequence.");
        }
    }
}
