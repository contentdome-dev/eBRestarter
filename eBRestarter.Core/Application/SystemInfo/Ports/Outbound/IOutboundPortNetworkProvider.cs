using System.Net.NetworkInformation;

namespace eBRestarter.Application.SystemInfo.Ports.Outbound;

public interface IOutboundPortNetworkProvider
{
    bool CheckIsNetworkAvailable();
    NetworkInterface[] RetrieveAllNetworkInterfaces();
}


