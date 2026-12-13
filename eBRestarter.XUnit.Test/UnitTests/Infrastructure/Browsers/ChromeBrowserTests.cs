using Microsoft.Extensions.Logging.Testing;
using NSubstitute;
using Shouldly;
using eBRestarter.Application.Browsers.ObjectArchetypes.Enums;
using eBRestarter.Application.Browsers.ObjectArchetypes.DTOs;
using eBRestarter.Infrastructure.Browsers.Adapters.Outbound.Chromium;

namespace eBRestarter.XUnit.Test.UnitTests.Infrastructure.Browsers;

[Trait("Category", "Unit")]
public class ChromeBrowserTests
{
    [Fact]
    public void ResolvePaths_ShouldTargetTheDefaultProfileOfTheDedicatedUserDataDirectory()
    {
        BrowserTestDoubles doubles = new();
        string expectedDefaultProfilePath = $@"{BrowserTestDoubles.ProfileOf(BrowserType.Chrome)}\Default";
        doubles.FileSystem.DirectoryExists(expectedDefaultProfilePath).Returns(true);
        doubles.FileSystem.GetDirectories(Arg.Any<string>(), Arg.Any<string>()).Returns([]);
        AdapterChromeBrowserWrapper browser = new(
            doubles.ProcessControl, doubles.Registry, doubles.FileSystem, doubles.ProcessService, doubles.StoragePaths,
            new FakeLogger<AdapterChromeBrowserWrapper>());

        BrowserPaths paths = browser.ResolvePaths();

        paths.CacheDirs.ShouldContain($@"{expectedDefaultProfilePath}\Cache\Cache_Data");
        paths.CookiesDirs.ShouldContain($@"{expectedDefaultProfilePath}\Local Storage");
    }
}
