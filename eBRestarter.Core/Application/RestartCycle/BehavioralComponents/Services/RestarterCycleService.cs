using Microsoft.Extensions.Logging;
using eBRestarter.Application.Browsers.BehavioralComponents.Helpers;
using eBRestarter.Application.Browsers.ObjectArchetypes.Enums;
using eBRestarter.Application.Browsers.Ports.Outbound;
using eBRestarter.Application.Cleanup.ObjectArchetypes.DTOs;
using eBRestarter.Application.Cleanup.UseCases;
using eBRestarter.Application.Common.Attributes;
using eBRestarter.Application.Common.ObjectArchetypes.Constants;
using eBRestarter.Application.Common.ObjectArchetypes.DTOs;
using eBRestarter.Application.Common.Ports.Outbound;
using eBRestarter.Application.RestartCycle.BehavioralComponents.Extensions;
using eBRestarter.Application.RestartCycle.ObjectArchetypes.DTOs;
using eBRestarter.Application.RestartCycle.ObjectArchetypes.Enums;
using eBRestarter.Application.RestartCycle.Ports.Inbound;
using eBRestarter.Application.Settings.ObjectArchetypes.Exceptions;
using eBRestarter.Application.Settings.Ports.Inbound;
using eBRestarter.Domain.Services;
using eBRestarter.Domain.ValueObjects;
using eBRestarter.Application.RestartCycle.BehavioralComponents.Handlers.Interfaces;

namespace eBRestarter.Application.RestartCycle.BehavioralComponents.Services;

public sealed class RestarterCycleService : IInboundPortRestarterCycleService
{
    private const string CycleScopePropertyName = "RestarterCycleId";
    private const int EmergencyCooldownSeconds = 5;
    private const int InitialDelaySeconds = 5;
    private const int SecondsPerHour = 3600;

    private readonly IBrowserCleanupScheduleService _browserCleanupScheduleService;
    private readonly IOutboundPortBrowserFactory _browserFactory;
    private readonly IInboundPortSettingsStore _settingsStore;
    private readonly IDelayPhaseHandler _delayPhaseHandler;
    private readonly IRunBrowserPhaseHandler _runBrowserPhaseHandler;
    private readonly DeleteBrowserContentUseCase _deleteBrowserContentUseCase;
    private readonly ILogger<RestarterCycleService> _logger;
    private readonly TimeProvider _timeProvider;
    private readonly IOutboundPortApplicationValidator<ManageRestarterCycleRequest> _validator;

    // Serializes start and stop so that two runs never overlap (an old run's cleanup could otherwise
    // close the browser of the new run or report "stopped" while the new run is active).
    private readonly SemaphoreSlim _lifecycleGate = new(1, 1);

    private CancellationTokenSource? _cancellationTokenSource;
    private Task? _runTask;
    private IOutboundPortBrowser? _currentBrowser;

    // Counts start requests as soon as they arrive, before they wait for the gate. A run that a newer start replaces
    // must not report "stopped" at its end: that report would reach the UI after the new start and show the new run
    // as stopped while it runs.
    private int _startRequests;

    public RestarterCycleService(
        IBrowserCleanupScheduleService browserCleanupScheduleService,
        IOutboundPortBrowserFactory browserFactory,
        IInboundPortSettingsStore settingsStore,
        IDelayPhaseHandler delayPhaseHandler,
        IRunBrowserPhaseHandler runBrowserPhaseHandler,
        DeleteBrowserContentUseCase deleteBrowserContentUseCase,
        ILogger<RestarterCycleService> logger,
        TimeProvider timeProvider,
        IOutboundPortApplicationValidator<ManageRestarterCycleRequest> validator)
    {
        _browserCleanupScheduleService = browserCleanupScheduleService;
        _browserFactory = browserFactory;
        _settingsStore = settingsStore;
        _delayPhaseHandler = delayPhaseHandler;
        _runBrowserPhaseHandler = runBrowserPhaseHandler;
        _deleteBrowserContentUseCase = deleteBrowserContentUseCase;
        _logger = logger;
        _timeProvider = timeProvider;
        _validator = validator;
    }

    public event EventHandler<RestarterCycleProgress>? ProgressChanged;

    public bool IsRunning
    {
        get
        {
            Task? currentRunTask = Volatile.Read(ref _runTask);

            if (currentRunTask is null)
            {
                return false;
            }

            return currentRunTask.IsCompleted is false;
        }
    }

    public async Task StartAsync()
    {
        int startRequest = Interlocked.Increment(ref _startRequests);

        Task cycleTask;

        await _lifecycleGate.WaitAsync().ConfigureAwait(false);

        try
        {
            await StopCoreAsync().ConfigureAwait(false);

            if (HasValidSettings() is false)
            {
                ReportProgress(RestartTaskState.Idle, 0, CycleNotice.InvalidSettings);

                return;
            }

            CancellationTokenSource cancellationTokenSource = new();

            _cancellationTokenSource = cancellationTokenSource;

            cycleTask = RunAsync(startRequest, cancellationTokenSource.Token);

            Volatile.Write(ref _runTask, cycleTask);
        }
        finally
        {
            _lifecycleGate.Release();
        }

        await cycleTask.ConfigureAwait(false);
    }

    public async Task StopAsync()
    {
        await _lifecycleGate.WaitAsync().ConfigureAwait(false);
        try
        {
            await StopCoreAsync().ConfigureAwait(false);
        }
        finally
        {
            _lifecycleGate.Release();
        }
    }

    private async Task StopCoreAsync()
    {
        CancellationTokenSource? cancellationTokenSource = _cancellationTokenSource;
        Task? cycleTask = _runTask;
        _cancellationTokenSource = null;
        Volatile.Write(ref _runTask, null);

        if (cancellationTokenSource is null)
        {
            return;
        }

        await cancellationTokenSource.CancelAsync().ConfigureAwait(false);

        if (cycleTask is not null)
        {
            // RunAsync handles all exceptions itself.
            await cycleTask.ConfigureAwait(false);
        }

        cancellationTokenSource.Dispose();
    }

    [ExceptionBoundary(ExceptionBoundaryKind.BackgroundLoop, Justification = "Top-level boundary for the continuous restarter cycle execution loop.")]
    private async Task RunAsync(int startRequest, CancellationToken cancellationToken)
    {
        using IDisposable? cycleScope = _logger.BeginScope(new Dictionary<string, object?> { [CycleScopePropertyName] = Guid.NewGuid().ToString("N") });

        CycleNotice finalNotice = CycleNotice.None;

        try
        {
            finalNotice = await RunCycleAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            _logger.LogCycleCancelled();
        }
        catch (Exception exception)
        {
            _logger.LogCycleFaulted(exception);
            finalNotice = CycleNotice.Faulted;
        }
        finally
        {
            await CloseCurrentBrowserAsync().ConfigureAwait(false);

            if (Volatile.Read(ref _startRequests) == startRequest)
            {
                ReportProgress(RestartTaskState.Idle, 0, finalNotice);
            }
        }
    }

    /// <summary>
    /// Runs the repeating browser restart and cleanup loop until cancelled or stopped by a terminal condition.
    /// </summary>
    /// <returns>The notice to show when the cycle ends on its own (it normally only ends through cancellation).</returns>
    private async Task<CycleNotice> RunCycleAsync(CancellationToken cancellationToken)
    {
        await _delayPhaseHandler.ExecuteAsync(RestartTaskState.InitialDelay, InitialDelaySeconds, CreateProgressReporter(CycleNotice.None), cancellationToken).ConfigureAwait(false);

        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();

            // The settings are read on every round so that changes apply from the next browser start on.
            if (TryCreateRequest(out ManageRestarterCycleRequest? request) is false)
            {
                return CycleNotice.InvalidSettings;
            }

            // A cleanup can already be due here, for example because the PC was off at midnight. It runs before the
            // browser starts, because a browser that has only just started cannot be closed reliably.
            CycleNotice missedCleanupNotice = await RunScheduledCleanupAsync(request.BrowserType, cancellationToken).ConfigureAwait(false);

            if (missedCleanupNotice != CycleNotice.None)
            {
                await _delayPhaseHandler.ExecuteAsync(RestartTaskState.Cooldown, EmergencyCooldownSeconds, CreateProgressReporter(missedCleanupNotice), cancellationToken).ConfigureAwait(false);
            }

            IOutboundPortBrowser browser = _browserFactory.Create(request.BrowserType);

            if (browser.Start(EVisitorLinks.SurfbarFor(request.Username)) is false)
            {
                await _delayPhaseHandler.ExecuteAsync(RestartTaskState.Cooldown, EmergencyCooldownSeconds, CreateProgressReporter(CycleNotice.BrowserStartFailed), cancellationToken).ConfigureAwait(false);
                continue;
            }

            _currentBrowser = browser;

            BrowserPhaseResult runPhaseResult = await _runBrowserPhaseHandler.ExecuteAsync(request, browser, CreateProgressReporter(CycleNotice.None), cancellationToken).ConfigureAwait(false);

            if (runPhaseResult == BrowserPhaseResult.BrowserClosed)
            {
                await CloseCurrentBrowserAsync().ConfigureAwait(false);
                await _delayPhaseHandler.ExecuteAsync(RestartTaskState.Cooldown, EmergencyCooldownSeconds, CreateProgressReporter(CycleNotice.BrowserClosedUnexpectedly), cancellationToken).ConfigureAwait(false);
                continue;
            }

            await CloseCurrentBrowserAsync().ConfigureAwait(false);

            CycleNotice cleanupNotice = await RunScheduledCleanupAsync(request.BrowserType, cancellationToken).ConfigureAwait(false);

            await _delayPhaseHandler.ExecuteAsync(RestartTaskState.Cooldown, request.PauseSeconds, CreateProgressReporter(cleanupNotice), cancellationToken).ConfigureAwait(false);
        }
    }

    private async Task<CycleNotice> RunScheduledCleanupAsync(BrowserType browserType, CancellationToken cancellationToken)
    {
        BrowserSettings browserSettings = _settingsStore.Current.Browser;

        if (_browserCleanupScheduleService.ShouldRunCleanupNow(browserSettings.DeleteBrowserCacheIntervalDays, browserSettings.NextBrowserDeleteCacheDate) is false)
        {
            return CycleNotice.None;
        }

        ReportProgress(RestartTaskState.Cleaning, 0);

        SynchronousProgress<DeleteBrowserContentProgress> progress = new(cleanupProgress =>
            ReportProgress(RestartTaskState.Cleaning, 0, CycleNotice.None, cleanupProgress.CompletedSteps, cleanupProgress.TotalSteps));

        DeleteBrowserContentResult result = await _deleteBrowserContentUseCase.ExecuteAsync(
            new DeleteBrowserContentRequest(browserType, DeleteCookies: true, DeleteCache: true, ForceCloseProcess: true),
            progress,
            cancellationToken).ConfigureAwait(false);

        ScheduleNextCleanup();

        string? failure = result switch
        {
            DeleteBrowserContentSuccess => null,
            DeleteBrowserContentProcessConflict => "the browser is still running",
            DeleteBrowserContentFailure failed => failed.Reason.ToString(),
            _ => "unknown result",
        };

        if (failure is null)
        {
            return CycleNotice.None;
        }

        _logger.LogScheduledCleanupIncomplete(failure);

        return CycleNotice.CleanupFailed;
    }

    private void ScheduleNextCleanup()
    {
        // Based on the latest settings: the user may have changed the interval meanwhile.
        DateTime today = _timeProvider.GetLocalNow().Date;

        try
        {
            _settingsStore.Update(config =>
            {
                if (config.Browser.IsCleanupEnabled is false)
                {
                    return config;
                }

                DateTime nextCleanupDate = _browserCleanupScheduleService.CalculateNextCleanupDateAfterRun(today, config.Browser.DeleteBrowserCacheIntervalDays);
                return config with { Browser = config.Browser.WithNextCleanupDate(nextCleanupDate) };
            });
        }
        catch (SettingsNotSavedException exception)
        {
            // The new date applies anyway, so the cleanup does not repeat at every round.
            _logger.LogNextCleanupDateSaveFailed(exception);
        }
    }

    private bool HasValidSettings()
    {
        ManageRestarterCycleRequest request = CreateRequest(_settingsStore.Current);

        return IsRequestValid(request);
    }

    private bool TryCreateRequest(out ManageRestarterCycleRequest request)
    {
        request = CreateRequest(_settingsStore.Current);

        return IsRequestValid(request);
    }

    private bool IsRequestValid(ManageRestarterCycleRequest request)
    {
        ValidationResult validationResult = _validator.Validate(request);
        if (validationResult.IsValid)
        {
            return true;
        }

        _logger.LogCycleInvalidSettings(validationResult.Errors[0].ErrorMessage);

        return false;
    }

    private static ManageRestarterCycleRequest CreateRequest(AppConfig config)
    {
        if (SurfBrowserHelper.TryResolve(config.Browser.Selected, out BrowserType browserType) is false)
        {
            browserType = SurfBrowserHelper.DefaultBrowser;
        }

        return new(
            BrowserType: browserType,
            Username: config.Username,
            RuntimeSeconds: config.Browser.RuntimeHours * SecondsPerHour,
            PauseSeconds: config.Browser.RuntimePauseSeconds,
            CheckBrowserAliveRoutine: config.Browser.CheckBrowserAliveRoutine);
    }

    private async Task CloseCurrentBrowserAsync()
    {
        IOutboundPortBrowser? browser = _currentBrowser;
        _currentBrowser = null;

        if (browser is not null)
        {
            await browser.CloseAsync(CancellationToken.None).ConfigureAwait(false);
        }
    }

    private Action<RestartTaskState, int> CreateProgressReporter(CycleNotice notice)
    {
        return (state, secondsRemaining) => ReportProgress(state, secondsRemaining, notice);
    }

    private void ReportProgress(RestartTaskState state, int secondsRemaining, CycleNotice notice = CycleNotice.None, int completedSteps = 0, int totalSteps = 0)
    {
        ProgressChanged?.Invoke(this, new RestarterCycleProgress(state, secondsRemaining, notice, completedSteps, totalSteps));
    }

    private sealed class SynchronousProgress<T> : IProgress<T>
    {
        private readonly Action<T> _handler;

        public SynchronousProgress(Action<T> handler)
        {
            _handler = handler;
        }

        public void Report(T value)
        {
            _handler(value);
        }
    }
}
