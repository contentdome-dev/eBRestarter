using eBRestarter.Core.Application.SystemInfo.ObjectArchetypes.DTOs;

namespace eBRestarter.Core.Application.SystemInfo.Ports.Inbound;

public interface IInboundPortNetworkInfoProvider
{
    bool IsNetworkAvailable();

    IEnumerable<NetworkStats> RetrieveActiveInterfaces();
}
