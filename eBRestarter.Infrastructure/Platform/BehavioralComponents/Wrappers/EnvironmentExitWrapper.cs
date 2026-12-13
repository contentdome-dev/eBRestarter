namespace eBRestarter.Infrastructure.Platform.BehavioralComponents.Wrappers;

public sealed class EnvironmentExitWrapper : IEnvironmentExitWrapper
{
    public void Exit(int exitCode)
    {
        Environment.Exit(exitCode);
    }
}
