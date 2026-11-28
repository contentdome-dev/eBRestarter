using eBRestarter.Core.Application.Browsers.Ports.Outbound;
using eBRestarter.Core.Application.RestartCycle.ObjectArchetypes.DTOs;
using eBRestarter.Core.Application.RestartCycle.ObjectArchetypes.Enums;
using eBRestarter.Core.Application.Settings.Ports.Inbound;

namespace eBRestarter.Core.Application.RestartCycle.BehavioralComponents.Handlers;

public sealed class RunBrowserPhaseHandler(IInboundPortSettingsStore settingsStore, TimeProvider timeProvider) : IRunBrowserPhaseHandler
{
    private const int BrowserAliveCheckIntervalSeconds = 5;
    private const int StartupGracePeriodSeconds = 2;

    private static readonly TimeSpan OneSecondInterval = TimeSpan.FromSeconds(1);

    private readonly IInboundPortSettingsStore _settingsStore = settingsStore;
    private readonly TimeProvider _timeProvider = timeProvider;

    public async Task<BrowserPhaseResult> ExecuteAsync(
        ManageRestarterCycleRequest request,
        IOutboundPortBrowser currentBrowser,
        Action<RestartTaskState, int> reportProgress,
        CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(currentBrowser);
        ArgumentNullException.ThrowIfNull(reportProgress);

        using var timer = new PeriodicTimer(OneSecondInterval, _timeProvider);

        for (int secondsRemaining = request.RuntimeSeconds; secondsRemaining >= 0; secondsRemaining--)
        {
            token.ThrowIfCancellationRequested();

            bool isAliveCheckDue =
                request.CheckBrowserAliveRoutine &&
                secondsRemaining < request.RuntimeSeconds - StartupGracePeriodSeconds &&
                secondsRemaining % BrowserAliveCheckIntervalSeconds == 0;

            if (isAliveCheckDue && !currentBrowser.IsRunning)
            {
                return BrowserPhaseResult.BrowserClosed;
            }

            // Read on every tick: the user may change the cleanup schedule while the browser runs.
            var browserSettings = _settingsStore.Current.Browser;
            if (browserSettings.DeleteBrowserCacheIntervalDays > 0
                && _timeProvider.GetLocalNow().DateTime >= browserSettings.NextBrowserDeleteCacheDate)
            {
                return BrowserPhaseResult.CleanupDue;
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
