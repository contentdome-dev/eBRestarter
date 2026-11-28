using System.Net.NetworkInformation;

namespace eBRestarter.Core.Application.SystemInfo.Ports.Outbound;

public interface IOutboundPortNetworkProvider
{
    bool CheckIsNetworkAvailable();
    NetworkInterface[] RetrieveAllNetworkInterfaces();
}


