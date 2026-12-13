using eBRestarter.Application.SystemInfo.Ports.Outbound;
using System.Net.NetworkInformation;

namespace eBRestarter.Infrastructure.SystemInfo.Adapters.Outbound;

public sealed class AdapterWindowsNetworkProvider : IOutboundPortNetworkProvider
{
    public bool CheckIsNetworkAvailable()
    {
        return NetworkInterface.GetIsNetworkAvailable();
    }

    public NetworkInterface[] RetrieveAllNetworkInterfaces()
    {
        return NetworkInterface.GetAllNetworkInterfaces();
    }
}


