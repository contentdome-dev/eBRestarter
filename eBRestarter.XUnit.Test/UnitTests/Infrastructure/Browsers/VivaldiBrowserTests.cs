using Microsoft.Extensions.Logging.Testing;
using NSubstitute;
using Shouldly;
using eBRestarter.Application.Browsers.ObjectArchetypes.Enums;
using eBRestarter.Application.Browsers.ObjectArchetypes.DTOs;
using eBRestarter.Infrastructure.Browsers.Adapters.Outbound.Chromium;

namespace eBRestarter.XUnit.Test.UnitTests.Infrastructure.Browsers;

[Trait("Category", "Unit")]
public class VivaldiBrowserTests
{
    private readonly BrowserTestDoubles _doubles = new();

    private AdapterVivaldiBrowserWrapper CreateVivaldi() => new(
        _doubles.ProcessControl, _doubles.Registry, _doubles.FileSystem, _doubles.ProcessService, _doubles.StoragePaths,
        new FakeLogger<AdapterVivaldiBrowserWrapper>());

    [Fact]
    public void BrowserVersion_ShouldReturnVersionFromUninstallKey_AndCleanIt()
    {
        _doubles.Registry.GetUserValue(Arg.Any<string>(), "DisplayVersion").Returns(null);
        _doubles.Registry.GetSystemValue(Arg.Any<string>(), "DisplayVersion").Returns("5.3.2679.55 (Stable channel)");

        CreateVivaldi().BrowserVersion.ShouldBe("5.3.2679.55");
    }

    [Fact]
    public void ResolvePaths_ShouldTargetTheDefaultProfileOfTheDedicatedUserDataDirectory()
    {
        string expectedDefaultProfilePath = $@"{BrowserTestDoubles.ProfileOf(BrowserType.Vivaldi)}\Default";
        _doubles.FileSystem.DirectoryExists(expectedDefaultProfilePath).Returns(true);
        _doubles.FileSystem.GetDirectories(Arg.Any<string>(), Arg.Any<string>()).Returns([]);

        BrowserPaths paths = CreateVivaldi().ResolvePaths();

        paths.CacheDirs.ShouldContain($@"{expectedDefaultProfilePath}\Service Worker");
        paths.CookiesDirs.ShouldContain($@"{expectedDefaultProfilePath}\IndexedDB");
    }
}
