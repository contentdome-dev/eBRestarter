using System.Security.Principal;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Testing;
using NSubstitute;
using Shouldly;
using eBRestarter.Core.Application.Common.ObjectArchetypes.Constants;
using eBRestarter.Core.Application.Platform.Ports.Outbound;
using eBRestarter.Infrastructure.SystemInfo.Adapters.Outbound;

namespace eBRestarter.XUnit.Test.MutationTests.Infrastructure.SystemInfo;

[Trait("Category", "Mutation")]
public sealed class AdapterWindowsSystemInfoProviderMutationTests
{
    private const string UserChoiceHttp = @"Software\Microsoft\Windows\Shell\Associations\UrlAssociations\http\UserChoice";
    private const string UserChoiceHttps = @"Software\Microsoft\Windows\Shell\Associations\UrlAssociations\https\UserChoice";

    [Theory]
    [InlineData("ChromeHTML", "FirefoxURL", 1)]
    [InlineData("ChromeHTML", "chromehtml", 0)]
    public void RetrieveCurrentStandardBrowserName_ShouldLogADebugEntry_OnlyWhenHttpAndHttpsUseDifferentBrowsers(
        string httpProgId, string httpsProgId, int expectedEntries)
    {
        var logger = new FakeLogger<AdapterWindowsSystemInfoProvider>();
        var registry = Substitute.For<IOutboundPortSystemConfigurationRepository>();
        registry.GetUserValue(UserChoiceHttp, "ProgId").Returns(httpProgId);
        registry.GetUserValue(UserChoiceHttps, "ProgId").Returns(httpsProgId);

        new AdapterWindowsSystemInfoProvider(logger, registry).RetrieveCurrentStandardBrowserName();

        var mismatchEntries = logger.Collector.GetSnapshot().Where(entry => entry.Id.Id == LogEventIds.OperatingSystem.DefaultBrowserMismatch).ToList();
        mismatchEntries.Count.ShouldBe(expectedEntries);
        mismatchEntries.ShouldAllBe(entry => entry.Level == LogLevel.Debug);
    }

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
