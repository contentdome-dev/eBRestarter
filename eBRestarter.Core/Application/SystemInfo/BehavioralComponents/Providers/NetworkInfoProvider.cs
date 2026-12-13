using eBRestarter.Application.SystemInfo.ObjectArchetypes.DTOs;
using eBRestarter.Application.SystemInfo.Ports.Inbound;
using eBRestarter.Application.SystemInfo.Ports.Outbound;
using System.Net.NetworkInformation;

namespace eBRestarter.Application.SystemInfo.BehavioralComponents.Providers;

public sealed class NetworkInfoProvider : IInboundPortNetworkInfoProvider
{
    private readonly IOutboundPortNetworkProvider _networkProvider;

    public NetworkInfoProvider(IOutboundPortNetworkProvider networkProvider)
    {
        _networkProvider = networkProvider;
    }


    public bool IsNetworkAvailable()
    {
        return _networkProvider.CheckIsNetworkAvailable();
    }

    public IEnumerable<NetworkStats> RetrieveActiveInterfaces()
    {
        NetworkInterface[] interfaces = _networkProvider.RetrieveAllNetworkInterfaces();

        foreach (NetworkInterface networkInterface in interfaces)
        {
            if (networkInterface.OperationalStatus != OperationalStatus.Up || networkInterface.NetworkInterfaceType == NetworkInterfaceType.Loopback)
            {
                continue;
            }

            IPv4InterfaceStatistics ipv4Statistics = networkInterface.GetIPv4Statistics();

            if (ipv4Statistics.BytesSent == 0 && ipv4Statistics.BytesReceived == 0)
            {
                continue;
            }

            yield return new NetworkStats(
                Name: networkInterface.Name,
                BytesReceived: ipv4Statistics.BytesReceived,
                BytesSent: ipv4Statistics.BytesSent,
                IsActive: true);
        }
    }
}
