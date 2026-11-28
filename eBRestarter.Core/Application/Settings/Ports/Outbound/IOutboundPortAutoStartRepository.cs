namespace eBRestarter.Core.Application.Settings.Ports.Outbound;

public interface IOutboundPortAutoStartRepository
{
    Task EnableAutoStartAsync();
    Task DisableAutoStartAsync();
    Task<bool> IsAutoStartEnabledAsync();
    void EnableAutoStart();
    void DisableAutoStart();
    Dictionary<string, object> RetrieveStartupEntries();
}
