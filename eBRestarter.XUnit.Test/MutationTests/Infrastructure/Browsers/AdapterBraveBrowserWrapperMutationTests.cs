using Microsoft.Extensions.Logging.Testing;
using Shouldly;
using eBRestarter.Infrastructure.Browsers.Adapters.Outbound;
using eBRestarter.XUnit.Test.UnitTests.Infrastructure.Browsers;

namespace eBRestarter.XUnit.Test.MutationTests.Infrastructure.Browsers;

[Trait("Category", "Mutation")]
public sealed class AdapterBraveBrowserWrapperMutationTests
{
    [Fact]
    public void ExtensionInstallUrl_ShouldPointToTheEBesucherAddOnInTheChromeWebStore()
    {
        var doubles = new BrowserTestDoubles();
        var sut = new AdapterBraveBrowserWrapper(
            doubles.ProcessControl, doubles.Registry, doubles.FileSystem, doubles.ProcessService, doubles.StoragePaths,
            new FakeLogger<AdapterBraveBrowserWrapper>());

        sut.ExtensionInstallUrl.ShouldBe("https://chrome.google.com/webstore/detail/ebesucher-addon/agchmcconfdfcenopioeilpgjngelefk");
    }
}
