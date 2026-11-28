using eBRestarter.Core.Application.RestartCycle.ObjectArchetypes.Enums;

namespace eBRestarter.Core.Application.RestartCycle.BehavioralComponents.Handlers;

public sealed class DelayPhaseHandler(TimeProvider timeProvider) : IDelayPhaseHandler
{
    private static readonly TimeSpan OneSecondInterval = TimeSpan.FromSeconds(1);

    private readonly TimeProvider _timeProvider = timeProvider;

    public async Task ExecuteAsync(
        RestartTaskState state,
        int totalSeconds,
        Action<RestartTaskState, int> reportProgress,
        CancellationToken token)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(totalSeconds);
        ArgumentNullException.ThrowIfNull(reportProgress);

        if (totalSeconds == 0)
        {
            token.ThrowIfCancellationRequested();
            reportProgress(state, 0);
            return;
        }

        using var timer = new PeriodicTimer(OneSecondInterval, _timeProvider);

        for (int secondsRemaining = totalSeconds; secondsRemaining >= 0; secondsRemaining--)
        {
            token.ThrowIfCancellationRequested();

            reportProgress(state, secondsRemaining);

            if (secondsRemaining > 0)
            {
                await timer.WaitForNextTickAsync(token).ConfigureAwait(false);
            }
        }
    }
}
