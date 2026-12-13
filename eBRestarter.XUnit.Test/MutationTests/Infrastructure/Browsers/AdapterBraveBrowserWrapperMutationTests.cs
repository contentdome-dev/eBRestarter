using Microsoft.Extensions.Logging.Testing;
using Shouldly;
using eBRestarter.XUnit.Test.UnitTests.Infrastructure.Browsers;
using eBRestarter.Infrastructure.Browsers.Adapters.Outbound.Chromium;

namespace eBRestarter.XUnit.Test.MutationTests.Infrastructure.Browsers;

[Trait("Category", "Mutation")]
public sealed class AdapterBraveBrowserWrapperMutationTests
{
    [Fact]
    public void ExtensionInstallUrl_ShouldPointToTheEBesucherAddOnInTheChromeWebStore()
    {
        BrowserTestDoubles doubles = new();
        AdapterBraveBrowserWrapper sut = new(
            doubles.ProcessControl, doubles.Registry, doubles.FileSystem, doubles.ProcessService, doubles.StoragePaths,
            new FakeLogger<AdapterBraveBrowserWrapper>());

        sut.ExtensionInstallUrl.ShouldBe("https://chrome.google.com/webstore/detail/ebesucher-addon/agchmcconfdfcenopioeilpgjngelefk");
    }
}
