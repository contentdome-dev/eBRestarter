using eBRestarter.Core.Application.Browsers.BehavioralComponents.Helpers;
using eBRestarter.Core.Application.Browsers.ObjectArchetypes.Enums;
using eBRestarter.Core.Application.Browsers.Ports.Outbound;
using eBRestarter.Core.Application.Cleanup.ObjectArchetypes.DTOs;
using eBRestarter.Core.Application.Cleanup.UseCases;
using eBRestarter.Core.Application.Common.Attributes;
using eBRestarter.Core.Application.Common.ObjectArchetypes.Constants;
using eBRestarter.Core.Application.Common.Ports.Outbound;
using eBRestarter.Core.Application.RestartCycle.BehavioralComponents.Handlers;
using eBRestarter.Core.Application.RestartCycle.ObjectArchetypes.DTOs;
using eBRestarter.Core.Application.RestartCycle.ObjectArchetypes.Enums;
using eBRestarter.Core.Application.RestartCycle.Ports.Inbound;
using eBRestarter.Core.Application.Settings.ObjectArchetypes.Exceptions;
using eBRestarter.Core.Application.Settings.Ports.Inbound;
using eBRestarter.Core.Domain.Services;
using eBRestarter.Core.Domain.ValueObjects;

namespace eBRestarter.Core.Application.RestartCycle.BehavioralComponents.Services;

public sealed class RestarterCycleService(
    IBrowserCleanupScheduleService browserCleanupScheduleService,
    IOutboundPortBrowserFactory browserFactory,
    IInboundPortSettingsStore settingsStore,
    IDelayPhaseHandler delayPhaseHandler,
    IRunBrowserPhaseHandler runBrowserPhaseHandler,
    DeleteBrowserContentUseCase deleteBrowserContentUseCase,
    IOutboundPortApplicationLogger<RestarterCycleService> logger,
    TimeProvider timeProvider,
    IOutboundPortApplicationValidator<ManageRestarterCycleRequest> validator) : IInboundPortRestarterCycleService
{
    private const string CycleScopePropertyName = "RestarterCycleId";
    private const int EmergencyCooldownSeconds = 5;
    private const int InitialDelaySeconds = 5;
    private const int SecondsPerHour = 3600;

    private readonly IBrowserCleanupScheduleService _browserCleanupScheduleService = browserCleanupScheduleService;
    private readonly IOutboundPortBrowserFactory _browserFactory = browserFactory;
    private readonly IInboundPortSettingsStore _settingsStore = settingsStore;
    private readonly IDelayPhaseHandler _delayPhaseHandler = delayPhaseHandler;
    private readonly IRunBrowserPhaseHandler _runBrowserPhaseHandler = runBrowserPhaseHandler;
    private readonly DeleteBrowserContentUseCase _deleteBrowserContentUseCase = deleteBrowserContentUseCase;
    private readonly IOutboundPortApplicationLogger<RestarterCycleService> _logger = logger;
    private readonly TimeProvider _timeProvider = timeProvider;
    private readonly IOutboundPortApplicationValidator<ManageRestarterCycleRequest> _validator = validator;

    // Serializes start and stop so that two runs never overlap (an old run's cleanup could otherwise
    // close the browser of the new run or report "stopped" while the new run is active).
    private readonly SemaphoreSlim _lifecycleGate = new(1, 1);

    private CancellationTokenSource? _cts;
    private Task? _runTask;
    private IOutboundPortBrowser? _currentBrowser;

    // Counts start requests as soon as they arrive, before they wait for the gate. A run that a newer start replaces
    // must not report "stopped" at its end: that report would reach the UI after the new start and show the new run
    // as stopped while it runs.
    private int _startRequests;

    public event EventHandler<RestarterCycleProgress>? ProgressChanged;

    public bool IsRunning => Volatile.Read(ref _runTask) is { IsCompleted: false };

    public async Task StartAsync()
    {
        int startRequest = Interlocked.Increment(ref _startRequests);
        Task run;

        await _lifecycleGate.WaitAsync().ConfigureAwait(false);
        try
        {
            await StopCoreAsync().ConfigureAwait(false);

            if (!TryCreateRequest(out _))
            {
                ReportProgress(RestartTaskState.Idle, 0, CycleNotice.InvalidSettings);
                return;
            }

            var cts = new CancellationTokenSource();
            _cts = cts;
            run = RunAsync(startRequest, cts.Token);
            Volatile.Write(ref _runTask, run);
        }
        finally
        {
            _lifecycleGate.Release();
        }

        await run.ConfigureAwait(false);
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
        var cts = _cts;
        var run = _runTask;
        _cts = null;
        Volatile.Write(ref _runTask, null);

        if (cts is null)
        {
            return;
        }

        await cts.CancelAsync().ConfigureAwait(false);

        if (run is not null)
        {
            // RunAsync handles all exceptions itself.
            await run.ConfigureAwait(false);
        }

        cts.Dispose();
    }

    [ExceptionBoundary(ExceptionBoundaryKind.BackgroundLoop, Justification = "Top-level boundary for the continuous restarter cycle execution loop.")]
    private async Task RunAsync(int startRequest, CancellationToken cancellationToken)
    {
        using var cycleScope = _logger.BeginScope(CycleScopePropertyName, Guid.NewGuid().ToString("N"));
        var finalNotice = CycleNotice.None;

        try
        {
            finalNotice = await RunCycleAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            _logger.LogDebug(
                LogEventIds.RestarterCycle.RestartSchedulerStopped,
                "Restarter cycle was cancelled by an explicit stop request.");
        }
        catch (Exception exception)
        {
            _logger.LogError(
                LogEventIds.RestarterCycle.CycleFaulted,
                exception,
                "The restarter cycle aborted with an unhandled fault.");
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

    /// <returns>The notice to show when the cycle ends on its own (it normally only ends through cancellation).</returns>
    private async Task<CycleNotice> RunCycleAsync(CancellationToken cancellationToken)
    {
        await _delayPhaseHandler.ExecuteAsync(RestartTaskState.InitialDelay, InitialDelaySeconds, Reporter(CycleNotice.None), cancellationToken).ConfigureAwait(false);

        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();

            // The settings are read on every round so that changes apply from the next browser start on.
            if (!TryCreateRequest(out var request))
            {
                return CycleNotice.InvalidSettings;
            }

            // A cleanup can already be due here, for example because the PC was off at midnight. It runs before the
            // browser starts, because a browser that has only just started cannot be closed reliably.
            var missedCleanupNotice = await RunScheduledCleanupAsync(request.BrowserType, cancellationToken).ConfigureAwait(false);

            if (missedCleanupNotice != CycleNotice.None)
            {
                await _delayPhaseHandler.ExecuteAsync(RestartTaskState.Cooldown, EmergencyCooldownSeconds, Reporter(missedCleanupNotice), cancellationToken).ConfigureAwait(false);
            }

            var browser = _browserFactory.Create(request.BrowserType);

            if (!browser.Start(EVisitorLinks.SurfbarFor(request.Username)))
            {
                await _delayPhaseHandler.ExecuteAsync(RestartTaskState.Cooldown, EmergencyCooldownSeconds, Reporter(CycleNotice.BrowserStartFailed), cancellationToken).ConfigureAwait(false);
                continue;
            }

            _currentBrowser = browser;

            var runPhaseResult = await _runBrowserPhaseHandler.ExecuteAsync(request, browser, Reporter(CycleNotice.None), cancellationToken).ConfigureAwait(false);

            if (runPhaseResult == BrowserPhaseResult.BrowserClosed)
            {
                await CloseCurrentBrowserAsync().ConfigureAwait(false);
                await _delayPhaseHandler.ExecuteAsync(RestartTaskState.Cooldown, EmergencyCooldownSeconds, Reporter(CycleNotice.BrowserClosedUnexpectedly), cancellationToken).ConfigureAwait(false);
                continue;
            }

            await CloseCurrentBrowserAsync().ConfigureAwait(false);

            var cleanupNotice = await RunScheduledCleanupAsync(request.BrowserType, cancellationToken).ConfigureAwait(false);

            await _delayPhaseHandler.ExecuteAsync(RestartTaskState.Cooldown, request.PauseSeconds, Reporter(cleanupNotice), cancellationToken).ConfigureAwait(false);
        }
    }

    private async Task<CycleNotice> RunScheduledCleanupAsync(BrowserType browserType, CancellationToken cancellationToken)
    {
        var browserSettings = _settingsStore.Current.Browser;

        if (!_browserCleanupScheduleService.ShouldRunCleanupNow(browserSettings.DeleteBrowserCacheIntervalDays, browserSettings.NextBrowserDeleteCacheDate))
        {
            return CycleNotice.None;
        }

        ReportProgress(RestartTaskState.Cleaning, 0);

        var progress = new SynchronousProgress<DeleteBrowserContentProgress>(cleanupProgress =>
            ReportProgress(RestartTaskState.Cleaning, 0, CycleNotice.None, cleanupProgress.CompletedSteps, cleanupProgress.TotalSteps));

        var result = await _deleteBrowserContentUseCase.ExecuteAsync(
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

        _logger.LogWarning(
            LogEventIds.Browser.BrowserCleanupFailed,
            "The scheduled browser cleanup did not complete: {Reason}",
            failure);

        return CycleNotice.CleanupFailed;
    }

    private void ScheduleNextCleanup()
    {
        // Based on the latest settings: the user may have changed the interval meanwhile.
        DateTime today = _timeProvider.GetLocalNow().Date;

        try
        {
            _settingsStore.Update(config => config.Browser.IsCleanupEnabled
                ? config with
                {
                    Browser = config.Browser.WithNextCleanupDate(
                        _browserCleanupScheduleService.CalculateNextCleanupDateAfterRun(today, config.Browser.DeleteBrowserCacheIntervalDays)),
                }
                : config);
        }
        catch (SettingsNotSavedException exception)
        {
            // The new date applies anyway, so the cleanup does not repeat at every round.
            _logger.LogWarning(
                LogEventIds.Configuration.ConfigurationSaveFailed,
                exception,
                "The date of the next browser cleanup could not be saved; it applies until eBRestarter ends.");
        }
    }

    private bool TryCreateRequest(out ManageRestarterCycleRequest request)
    {
        request = CreateRequest(_settingsStore.Current);

        var validationResult = _validator.Validate(request);
        if (validationResult.IsValid)
        {
            return true;
        }

        _logger.LogWarning(
            LogEventIds.RestarterCycle.CycleFaulted,
            "The restarter cycle cannot run with the current settings: {Reason}",
            validationResult.Errors[0].ErrorMessage);

        return false;
    }

    private static ManageRestarterCycleRequest CreateRequest(AppConfig config) => new(
        BrowserType: SurfBrowserHelper.TryResolve(config.Browser.Selected, out var selected) ? selected : SurfBrowserHelper.DefaultBrowser,
        Username: config.Username,
        RuntimeSeconds: config.Browser.RuntimeHours * SecondsPerHour,
        PauseSeconds: config.Browser.RuntimePauseSeconds,
        CheckBrowserAliveRoutine: config.Browser.CheckBrowserAliveRoutine);

    private async Task CloseCurrentBrowserAsync()
    {
        var browser = _currentBrowser;
        _currentBrowser = null;

        if (browser is not null)
        {
            await browser.CloseAsync(CancellationToken.None).ConfigureAwait(false);
        }
    }

    private Action<RestartTaskState, int> Reporter(CycleNotice notice) =>
        (state, secondsRemaining) => ReportProgress(state, secondsRemaining, notice);

    private void ReportProgress(RestartTaskState state, int secondsRemaining, CycleNotice notice = CycleNotice.None, int completedSteps = 0, int totalSteps = 0)
    {
        ProgressChanged?.Invoke(this, new RestarterCycleProgress(state, secondsRemaining, notice, completedSteps, totalSteps));
    }

    private sealed class SynchronousProgress<T>(Action<T> handler) : IProgress<T>
    {
        public void Report(T value) => handler(value);
    }
}
