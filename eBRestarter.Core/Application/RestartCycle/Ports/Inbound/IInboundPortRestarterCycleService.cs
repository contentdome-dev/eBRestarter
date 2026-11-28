using eBRestarter.Core.Application.RestartCycle.ObjectArchetypes.DTOs;

namespace eBRestarter.Core.Application.RestartCycle.Ports.Inbound;

/// <summary>
/// Runs the surf browser in a loop: start, run for the configured time, close, cooldown, and the scheduled
/// cleanup of the browser profile. All parameters come from the current settings.
/// </summary>
public interface IInboundPortRestarterCycleService
{
    /// <summary>
    /// Raised on every state change and every second of a countdown, on a thread pool thread.
    /// </summary>
    event EventHandler<RestarterCycleProgress> ProgressChanged;

    bool IsRunning { get; }

    /// <summary>
    /// Stops a running cycle and starts a new one. The returned task completes when the new cycle ends.
    /// </summary>
    Task StartAsync();

    /// <summary>
    /// Stops the running cycle and waits until it has closed the browser.
    /// </summary>
    Task StopAsync();
}
