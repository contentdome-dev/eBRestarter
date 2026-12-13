using Microsoft.Extensions.Logging.Testing;
using NSubstitute;
using Shouldly;
using eBRestarter.Application.Browsers.ObjectArchetypes.Enums;
using eBRestarter.Application.Browsers.ObjectArchetypes.DTOs;
using eBRestarter.Infrastructure.Browsers.Adapters.Outbound.Chromium;

namespace eBRestarter.XUnit.Test.UnitTests.Infrastructure.Browsers;

[Trait("Category", "Unit")]
public class ChromiumBrowserBaseTests
{
    private const string ChromeExtensionId = "agchmcconfdfcenopioeilpgjngelefk";

    private readonly BrowserTestDoubles _doubles = new();

    private AdapterChromeBrowserWrapper CreateChrome() => new(
        _doubles.ProcessControl, _doubles.Registry, _doubles.FileSystem, _doubles.ProcessService, _doubles.StoragePaths,
        new FakeLogger<AdapterChromeBrowserWrapper>());

    [Fact]
    public void IsExtensionInstalled_ShouldReturnTrue_WhenExtensionFolderExistsInDedicatedProfile()
    {
        string defaultProfilePath = $@"{BrowserTestDoubles.ProfileOf(BrowserType.Chrome)}\Default";
        _doubles.FileSystem.DirectoryExists(defaultProfilePath).Returns(true);
        _doubles.FileSystem.DirectoryExists($@"{defaultProfilePath}\Extensions\{ChromeExtensionId}").Returns(true);

        CreateChrome().IsExtensionInstalled().ShouldBeTrue();
    }

    [Fact]
    public void IsExtensionInstalled_ShouldReturnFalse_WhenExtensionFolderIsMissing()
    {
        _doubles.FileSystem.DirectoryExists(Arg.Any<string>()).Returns(false);

        CreateChrome().IsExtensionInstalled().ShouldBeFalse();
    }

    [Fact]
    public void ResolvePaths_ShouldNeverPointIntoTheUsersOwnBrowserProfile()
    {
        _doubles.FileSystem.DirectoryExists(Arg.Any<string>()).Returns(true);
        _doubles.FileSystem.GetDirectories(Arg.Any<string>(), Arg.Any<string>()).Returns([]);

        BrowserPaths paths = CreateChrome().ResolvePaths();

        paths.CacheDirs.Concat(paths.CookiesDirs).Concat(paths.ExtensionsDirs)
            .ShouldAllBe(path => path.StartsWith(BrowserTestDoubles.ProfileOf(BrowserType.Chrome) + @"\", StringComparison.Ordinal));
    }

    [Fact]
    public void Start_ShouldUseSeparateUserDataDirectory()
    {
        _doubles.FileSystem.FileExists(Arg.Any<string>()).Returns(true);
        string profile = BrowserTestDoubles.ProfileOf(BrowserType.Chrome);

        CreateChrome().Start("https://example.com");

        _doubles.ProcessControl.Received(1).OpenUrlInBrowser(
            Arg.Any<string>(),
            $"--user-data-dir=\"{profile}\" --no-first-run --no-default-browser-check \"https://example.com\"");
    }
}
