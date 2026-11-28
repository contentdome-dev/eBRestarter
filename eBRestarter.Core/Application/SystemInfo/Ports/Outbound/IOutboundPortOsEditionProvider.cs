namespace eBRestarter.Core.Application.SystemInfo.Ports.Outbound;

public interface IOutboundPortOsEditionProvider
{
    Task<string> RetrieveOsEditionAsync();
}
