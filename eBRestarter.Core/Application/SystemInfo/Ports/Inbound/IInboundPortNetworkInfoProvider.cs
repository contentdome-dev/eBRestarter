using eBRestarter.Application.SystemInfo.ObjectArchetypes.DTOs;

namespace eBRestarter.Application.SystemInfo.Ports.Inbound;

public interface IInboundPortNetworkInfoProvider
{
    bool IsNetworkAvailable();

    IEnumerable<NetworkStats> RetrieveActiveInterfaces();
}
