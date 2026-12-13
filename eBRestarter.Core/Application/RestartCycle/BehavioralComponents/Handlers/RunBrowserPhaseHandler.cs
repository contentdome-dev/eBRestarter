using eBRestarter.Application.Browsers.Ports.Outbound;
using eBRestarter.Application.RestartCycle.BehavioralComponents.Handlers.Interfaces;
using eBRestarter.Application.RestartCycle.ObjectArchetypes.DTOs;
using eBRestarter.Application.RestartCycle.ObjectArchetypes.Enums;
using eBRestarter.Application.Settings.Ports.Inbound;
using eBRestarter.Domain.ValueObjects;

namespace eBRestarter.Application.RestartCycle.BehavioralComponents.Handlers;

public sealed class RunBrowserPhaseHandler : IRunBrowserPhaseHandler
{
    private const int BrowserAliveCheckIntervalSeconds = 5;
    private const int StartupGracePeriodSeconds = 2;

    private static readonly TimeSpan OneSecondInterval = TimeSpan.FromSeconds(1);

    private readonly IInboundPortSettingsStore _settingsStore;
    private readonly TimeProvider _timeProvider;

    public RunBrowserPhaseHandler(IInboundPortSettingsStore settingsStore, TimeProvider timeProvider)
    {
        _settingsStore = settingsStore;
        _timeProvider = timeProvider;
    }

    public async Task<BrowserPhaseResult> ExecuteAsync(
        ManageRestarterCycleRequest request,
        IOutboundPortBrowser currentBrowser,
        Action<RestartTaskState, int> reportProgress,
        CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(currentBrowser);
        ArgumentNullException.ThrowIfNull(reportProgress);

        using PeriodicTimer timer = new(OneSecondInterval, _timeProvider);

        for (int secondsRemaining = request.RuntimeSeconds; secondsRemaining >= 0; secondsRemaining--)
        {
            token.ThrowIfCancellationRequested();

            int elapsedSeconds = request.RuntimeSeconds - secondsRemaining;
            bool isPastStartupGracePeriod = elapsedSeconds > StartupGracePeriodSeconds;
            bool isCheckIntervalTick = secondsRemaining % BrowserAliveCheckIntervalSeconds == 0;

            if (request.CheckBrowserAliveRoutine && isPastStartupGracePeriod && isCheckIntervalTick && currentBrowser.IsRunning is false)
            {
                return BrowserPhaseResult.BrowserClosed;
            }

            // Read on every tick: the user may change the cleanup schedule while the browser runs.
            BrowserSettings browserSettings = _settingsStore.Current.Browser;

            if (browserSettings.IsCleanupEnabled)
            {
                DateTime currentTime = _timeProvider.GetLocalNow().DateTime;

                if (currentTime >= browserSettings.NextBrowserDeleteCacheDate)
                {
                    return BrowserPhaseResult.CleanupDue;
                }
            }

            reportProgress(RestartTaskState.Running, secondsRemaining);

            if (secondsRemaining > 0)
            {
                await timer.WaitForNextTickAsync(token).ConfigureAwait(false);
            }
        }

        return BrowserPhaseResult.Completed;
    }
}
