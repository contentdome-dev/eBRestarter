using Microsoft.Extensions.Logging.Testing;
using NSubstitute;
using Shouldly;
using eBRestarter.Core.Application.Browsers.ObjectArchetypes.Enums;
using eBRestarter.Infrastructure.Browsers.Adapters.Outbound;

namespace eBRestarter.XUnit.Test.UnitTests.Infrastructure.Browsers;

[Trait("Category", "Unit")]
public class ChromeBrowserTests
{
    [Fact]
    public void ResolvePaths_ShouldTargetTheDefaultProfileOfTheDedicatedUserDataDirectory()
    {
        var doubles = new BrowserTestDoubles();
        string expectedDefaultProfilePath = $@"{BrowserTestDoubles.ProfileOf(BrowserType.Chrome)}\Default";
        doubles.FileSystem.DirectoryExists(expectedDefaultProfilePath).Returns(true);
        doubles.FileSystem.GetDirectories(Arg.Any<string>(), Arg.Any<string>()).Returns([]);
        var browser = new AdapterChromeBrowserWrapper(
            doubles.ProcessControl, doubles.Registry, doubles.FileSystem, doubles.ProcessManager, doubles.StoragePaths,
            new FakeLogger<AdapterChromeBrowserWrapper>());

        var paths = browser.ResolvePaths();

        paths.CacheDirs.ShouldContain($@"{expectedDefaultProfilePath}\Cache\Cache_Data");
        paths.CookiesDirs.ShouldContain($@"{expectedDefaultProfilePath}\Local Storage");
    }
}
