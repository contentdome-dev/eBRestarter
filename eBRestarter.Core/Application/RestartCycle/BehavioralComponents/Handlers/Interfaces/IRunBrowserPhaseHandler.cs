using eBRestarter.Application.Browsers.Ports.Outbound;
using eBRestarter.Application.RestartCycle.ObjectArchetypes.DTOs;
using eBRestarter.Application.RestartCycle.ObjectArchetypes.Enums;

namespace eBRestarter.Application.RestartCycle.BehavioralComponents.Handlers.Interfaces;

public interface IRunBrowserPhaseHandler
{
    /// <summary>
    /// Keeps the browser running for <see cref="ManageRestarterCycleRequest.RuntimeSeconds"/>, watches it if
    /// requested and ends early when the browser was closed or a cleanup is due.
    /// </summary>
    Task<BrowserPhaseResult> ExecuteAsync(
        ManageRestarterCycleRequest request,
        IOutboundPortBrowser currentBrowser,
        Action<RestartTaskState, int> reportProgress,
        CancellationToken token);
}
