using eBRestarter.Core.Application.Browsers.Ports.Outbound;
using eBRestarter.Core.Application.RestartCycle.ObjectArchetypes.DTOs;
using eBRestarter.Core.Application.RestartCycle.ObjectArchetypes.Enums;

namespace eBRestarter.Core.Application.RestartCycle.BehavioralComponents.Handlers;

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
