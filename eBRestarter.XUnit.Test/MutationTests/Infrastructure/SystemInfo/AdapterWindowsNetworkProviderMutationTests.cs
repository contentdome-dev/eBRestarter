using System.Net.NetworkInformation;
using Shouldly;
using eBRestarter.Infrastructure.SystemInfo.Adapters.Outbound;

namespace eBRestarter.XUnit.Test.MutationTests.Infrastructure.SystemInfo;

/// <summary>
/// Read-only queries of the network state; nothing is sent.
/// </summary>
[Trait("Category", "Mutation")]
public sealed class AdapterWindowsNetworkProviderMutationTests
{
    [Fact]
    public void CheckIsNetworkAvailable_ShouldReportTheStateOfTheOperatingSystem()
    {
        new AdapterWindowsNetworkProvider().CheckIsNetworkAvailable().ShouldBe(NetworkInterface.GetIsNetworkAvailable());
    }

    [Fact]
    public void RetrieveAllNetworkInterfaces_ShouldIncludeTheLoopbackInterface()
    {
        NetworkInterface[] interfaces = new AdapterWindowsNetworkProvider().RetrieveAllNetworkInterfaces();

        interfaces.ShouldNotBeNull();
        interfaces.ShouldContain(networkInterface => networkInterface.NetworkInterfaceType == NetworkInterfaceType.Loopback);
    }
}
