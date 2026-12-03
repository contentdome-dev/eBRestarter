using System.Security.Principal;
using Microsoft.Extensions.Logging.Testing;
using NSubstitute;
using Shouldly;
using eBRestarter.Core.Application.Platform.Ports.Outbound;
using eBRestarter.Infrastructure.SystemInfo.Adapters.Outbound;

namespace eBRestarter.XUnit.Test.MutationTests.Infrastructure.SystemInfo;

[Trait("Category", "Mutation")]
public sealed class AdapterWindowsSystemInfoProviderMutationTests
{
    [Fact]
    public void IsUserAdministrator_ShouldReportWhetherTheCurrentUserIsAnAdministrator()
    {
        using var identity = WindowsIdentity.GetCurrent();
        bool expected = new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator);
        var sut = new AdapterWindowsSystemInfoProvider(
            new FakeLogger<AdapterWindowsSystemInfoProvider>(),
            Substitute.For<IOutboundPortSystemConfigurationRepository>());

        sut.IsUserAdministrator().ShouldBe(expected);
    }
}
