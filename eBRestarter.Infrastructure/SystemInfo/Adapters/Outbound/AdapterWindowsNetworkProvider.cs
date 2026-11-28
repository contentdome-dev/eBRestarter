using System.Net.NetworkInformation;
using eBRestarter.Core.Application.SystemInfo.Ports.Outbound;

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


