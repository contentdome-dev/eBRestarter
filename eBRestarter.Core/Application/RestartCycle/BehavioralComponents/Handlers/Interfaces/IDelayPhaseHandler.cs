using eBRestarter.Application.RestartCycle.ObjectArchetypes.Enums;

namespace eBRestarter.Application.RestartCycle.BehavioralComponents.Handlers.Interfaces;

public interface IDelayPhaseHandler
{
    /// <summary>
    /// Counts down <paramref name="totalSeconds"/> and reports every second.
    /// </summary>
    Task ExecuteAsync(RestartTaskState state, int totalSeconds, Action<RestartTaskState, int> reportProgress, CancellationToken token);
}
