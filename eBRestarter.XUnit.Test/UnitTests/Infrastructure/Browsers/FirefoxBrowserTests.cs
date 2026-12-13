using Microsoft.Extensions.Logging.Testing;
using NSubstitute;
using Shouldly;
using eBRestarter.Application.Browsers.ObjectArchetypes.Enums;
using eBRestarter.Application.Browsers.ObjectArchetypes.DTOs;
using eBRestarter.Infrastructure.Browsers.Adapters.Outbound.Gecko;

namespace eBRestarter.XUnit.Test.UnitTests.Infrastructure.Browsers;

[Trait("Category", "Unit")]
public class FirefoxBrowserTests
{
    private const string AddOnFileName = "{76e6445a-74a5-4c26-9afc-95dae514cb77}.xpi";

    private readonly BrowserTestDoubles _doubles = new();

    private static string Profile => BrowserTestDoubles.ProfileOf(BrowserType.Firefox);

    private AdapterFirefoxBrowserWrapper CreateFirefox() => new(
        _doubles.ProcessControl, _doubles.Registry, _doubles.FileSystem, _doubles.ProcessService, _doubles.StoragePaths,
        new FakeLogger<AdapterFirefoxBrowserWrapper>());

    [Fact]
    public void ResolvePaths_ShouldPointIntoTheDedicatedProfileOnly()
    {
        BrowserPaths paths = CreateFirefox().ResolvePaths();

        paths.CacheDirs.ShouldBe([$@"{Profile}\cache2\entries", $@"{Profile}\startupCache"]);
        paths.CookiesDirs.ShouldBe([$@"{Profile}\storage\default"]);
        paths.CookieFiles.ShouldBe([$@"{Profile}\cookies.sqlite", $@"{Profile}\cookies.sqlite-wal", $@"{Profile}\cookies.sqlite-shm"]);
        paths.ExtensionsDirs.ShouldBe([$@"{Profile}\extensions"]);
    }

    [Fact]
    public void IsExtensionInstalled_ShouldReturnTrue_WhenXpiFileExists()
    {
        _doubles.FileSystem.DirectoryExists($@"{Profile}\extensions").Returns(true);
        _doubles.FileSystem.FileExists($@"{Profile}\extensions\{AddOnFileName}").Returns(true);

        CreateFirefox().IsExtensionInstalled().ShouldBeTrue();
    }

    [Fact]
    public void IsExtensionInstalled_ShouldReturnTrue_WhenExtractedFolderExists()
    {
        _doubles.FileSystem.DirectoryExists($@"{Profile}\extensions").Returns(true);
        _doubles.FileSystem.DirectoryExists($@"{Profile}\extensions\{{76e6445a-74a5-4c26-9afc-95dae514cb77}}").Returns(true);

        CreateFirefox().IsExtensionInstalled().ShouldBeTrue();
    }

    [Fact]
    public void Start_ShouldUseTheDedicatedProfile()
    {
        _doubles.FileSystem.FileExists(Arg.Any<string>()).Returns(true);

        CreateFirefox().Start("https://example.com");

        _doubles.ProcessControl.Received(1).OpenUrlInBrowser(Arg.Any<string>(), $"-profile \"{Profile}\" \"https://example.com\"");
    }
}
