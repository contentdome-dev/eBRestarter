using Microsoft.Extensions.Logging.Testing;
using NSubstitute;
using Shouldly;
using eBRestarter.Core.Application.Browsers.ObjectArchetypes.Enums;
using eBRestarter.Infrastructure.Browsers.Adapters.Outbound;

namespace eBRestarter.XUnit.Test.UnitTests.Infrastructure.Browsers;

[Trait("Category", "Unit")]
public class EdgeBrowserTests
{
    [Fact]
    public void ResolvePaths_ShouldTargetTheDefaultProfileOfTheDedicatedUserDataDirectory()
    {
        var doubles = new BrowserTestDoubles();
        string expectedDefaultProfilePath = $@"{BrowserTestDoubles.ProfileOf(BrowserType.Edge)}\Default";
        doubles.FileSystem.DirectoryExists(expectedDefaultProfilePath).Returns(true);
        doubles.FileSystem.GetDirectories(Arg.Any<string>(), Arg.Any<string>()).Returns([]);
        var browser = new AdapterEdgeBrowserWrapper(
            doubles.ProcessControl, doubles.Registry, doubles.FileSystem, doubles.ProcessService, doubles.StoragePaths,
            new FakeLogger<AdapterEdgeBrowserWrapper>());

        var paths = browser.ResolvePaths();

        paths.CacheDirs.ShouldContain($@"{expectedDefaultProfilePath}\GPUCache");
        paths.CookiesDirs.ShouldContain($@"{expectedDefaultProfilePath}\Network");
    }
}
