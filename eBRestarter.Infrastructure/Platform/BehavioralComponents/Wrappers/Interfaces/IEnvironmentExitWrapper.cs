namespace eBRestarter.Infrastructure.Platform.BehavioralComponents.Wrappers.Interfaces;

/// <summary>
/// Ends the process. Only this wrapper calls <see cref="Environment.Exit(int)"/>; the clean-up before it stays in the adapter.
/// </summary>
public interface IEnvironmentExitWrapper
{
    /// <summary>Ends the process with <paramref name="exitCode"/>; the call does not return.</summary>
    void Exit(int exitCode);
}
