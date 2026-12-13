using Microsoft.Extensions.Logging.Testing;
using NSubstitute;
using Shouldly;
using eBRestarter.Application.Browsers.ObjectArchetypes.Enums;
using eBRestarter.Application.Browsers.ObjectArchetypes.DTOs;
using eBRestarter.Infrastructure.Browsers.Adapters.Outbound.Chromium;

namespace eBRestarter.XUnit.Test.UnitTests.Infrastructure.Browsers;

[Trait("Category", "Unit")]
public class EdgeBrowserTests
{
    [Fact]
    public void ResolvePaths_ShouldTargetTheDefaultProfileOfTheDedicatedUserDataDirectory()
    {
        BrowserTestDoubles doubles = new();
        string expectedDefaultProfilePath = $@"{BrowserTestDoubles.ProfileOf(BrowserType.Edge)}\Default";
        doubles.FileSystem.DirectoryExists(expectedDefaultProfilePath).Returns(true);
        doubles.FileSystem.GetDirectories(Arg.Any<string>(), Arg.Any<string>()).Returns([]);
        AdapterEdgeBrowserWrapper browser = new(
            doubles.ProcessControl, doubles.Registry, doubles.FileSystem, doubles.ProcessService, doubles.StoragePaths,
            new FakeLogger<AdapterEdgeBrowserWrapper>());

        BrowserPaths paths = browser.ResolvePaths();

        paths.CacheDirs.ShouldContain($@"{expectedDefaultProfilePath}\GPUCache");
        paths.CookiesDirs.ShouldContain($@"{expectedDefaultProfilePath}\Network");
    }
}
