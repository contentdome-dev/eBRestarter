using eBRestarter.Core.Application.RestartCycle.ObjectArchetypes.Enums;

namespace eBRestarter.Core.Application.RestartCycle.BehavioralComponents.Handlers;

public interface IDelayPhaseHandler
{
    /// <summary>
    /// Counts down <paramref name="totalSeconds"/> and reports every second.
    /// </summary>
    Task ExecuteAsync(RestartTaskState state, int totalSeconds, Action<RestartTaskState, int> reportProgress, CancellationToken token);
}
