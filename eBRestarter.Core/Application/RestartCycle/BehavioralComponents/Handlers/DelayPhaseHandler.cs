using eBRestarter.Application.RestartCycle.BehavioralComponents.Handlers.Interfaces;
using eBRestarter.Application.RestartCycle.ObjectArchetypes.Enums;

namespace eBRestarter.Application.RestartCycle.BehavioralComponents.Handlers;

public sealed class DelayPhaseHandler : IDelayPhaseHandler
{
    private static readonly TimeSpan OneSecondInterval = TimeSpan.FromSeconds(1);

    private readonly TimeProvider _timeProvider;

    public DelayPhaseHandler(TimeProvider timeProvider)
    {
        _timeProvider = timeProvider;
    }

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

        using PeriodicTimer timer = new(OneSecondInterval, _timeProvider);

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
