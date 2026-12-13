namespace eBRestarter.Application.SystemInfo.Ports.Outbound;

public interface IOutboundPortOsEditionProvider
{
    Task<string> RetrieveOsEditionAsync();
}
