namespace eBRestarter.Application.Settings.Ports.Outbound;

public interface IOutboundPortAutoStartRepository
{
    Task EnableAutoStartAsync();

    Task DisableAutoStartAsync();
    /// <summary>
    /// <see langword="true"/> only if Windows starts this eBRestarter: the entry exists, names this program file and is
    /// not switched off in the Task Manager.
    /// </summary>
    ///
    Task<bool> IsAutoStartEnabledAsync();

    void EnableAutoStart();

    void DisableAutoStart();

    Dictionary<string, object> RetrieveStartupEntries();
}
