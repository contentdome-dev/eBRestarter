using Microsoft.Extensions.Logging.Testing;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Shouldly;
using eBRestarter.Application.Browsers.ObjectArchetypes.Enums;
using eBRestarter.XUnit.Test.UnitTests.Infrastructure.Browsers;
using eBRestarter.Application.Browsers.ObjectArchetypes.DTOs;
using eBRestarter.Infrastructure.Browsers.Adapters.Outbound.Chromium;

namespace eBRestarter.XUnit.Test.MutationTests.Infrastructure.Browsers;

/// <summary>
/// Exercised through Chrome; registry, file system and process control are substitutes, so nothing is started.
/// </summary>
[Trait("Category", "Mutation")]
public sealed class AdapterChromiumBrowserBaseWrapperMutationTests
{
    private const string AppPathsExecutable = @"D:\AppPaths\chrome.exe";
    private const string ChromeExtensionId = "agchmcconfdfcenopioeilpgjngelefk";
    private const string ClientExecutable = @"D:\Client\chrome.exe";
    private const string LocalAppDataExecutable = @"C:\Local\Google\Chrome\Application\chrome.exe";
    private const string MachineUninstallExecutable = @"D:\Machine\chrome.exe";
    private const string ProgramFilesExecutable = @"C:\PF\Google\Chrome\Application\chrome.exe";
    private const string ProgramFilesX86Executable = @"C:\PF86\Google\Chrome\Application\chrome.exe";
    private const string UserUninstallExecutable = @"D:\User\chrome.exe";
    private const string Wow64UninstallExecutable = @"D:\Wow\chrome.exe";

    private readonly BrowserTestDoubles _doubles = new();

    public AdapterChromiumBrowserBaseWrapperMutationTests()
    {
        _doubles.FileSystem.ResolveEnvironmentPath("ProgramFiles").Returns(@"C:\PF");
        _doubles.FileSystem.ResolveEnvironmentPath("ProgramFiles(x86)").Returns(@"C:\PF86");
        _doubles.FileSystem.ResolveEnvironmentPath("LocalAppData").Returns(@"C:\Local");
    }

    private static string Profile => BrowserTestDoubles.ProfileOf(BrowserType.Chrome);

    public static TheoryData<string> ExecutableCandidates => new()
    {
        AppPathsExecutable,
        ClientExecutable,
        MachineUninstallExecutable,
        Wow64UninstallExecutable,
        UserUninstallExecutable,
        ProgramFilesExecutable,
        ProgramFilesX86Executable,
        LocalAppDataExecutable,
    };

    [Theory]
    [MemberData(nameof(ExecutableCandidates))]
    public void Start_ShouldFindTheExecutable_WhenOnlyThisCandidateExists(string candidate)
    {
        RegisterAllInstallLocations();
        _doubles.FileSystem.FileExists(candidate).Returns(true);
        AdapterChromeBrowserWrapper sut = CreateChrome();

        bool started = sut.Start("https://example.com");

        started.ShouldBeTrue();
        sut.IsInstalled.ShouldBeTrue();
        _doubles.ProcessControl.Received(1).OpenUrlInBrowser(candidate, Arg.Any<string>());
    }

    [Fact]
    public void Start_ShouldPreferTheAppPathsRegistration_WhenEveryCandidateExists()
    {
        RegisterAllInstallLocations();
        _doubles.FileSystem.FileExists(Arg.Any<string>()).Returns(true);

        CreateChrome().Start("https://example.com");

        _doubles.ProcessControl.Received(1).OpenUrlInBrowser(AppPathsExecutable, Arg.Any<string>());
    }

    [Fact]
    public void Start_ShouldFallBackToProgramFiles_WhenTheRegistryHasNoInstallLocation()
    {
        _doubles.FileSystem.FileExists(Arg.Any<string>()).Returns(true);

        bool started = CreateChrome().Start("https://example.com");

        started.ShouldBeTrue();
        _doubles.ProcessControl.Received(1).OpenUrlInBrowser(ProgramFilesExecutable, Arg.Any<string>());
    }

    [Fact]
    public void IsInstalled_ShouldBeFalse_WhenNoCandidateExists()
    {
        RegisterAllInstallLocations();

        CreateChrome().IsInstalled.ShouldBeFalse();
    }

    [Fact]
    public void ResolvePaths_ShouldCoverTheDefaultProfileAndEveryAdditionalProfile()
    {
        string defaultProfile = $@"{Profile}\Default";
        string secondProfile = $@"{Profile}\Profile 1";
        _doubles.FileSystem.DirectoryExists(defaultProfile).Returns(true);
        _doubles.FileSystem.GetDirectories(Profile, "Profile *").Returns([secondProfile]);

        BrowserPaths paths = CreateChrome().ResolvePaths();

        paths.CacheDirs.ShouldBe(
        [
            $@"{defaultProfile}\Cache\Cache_Data", $@"{defaultProfile}\Service Worker", $@"{defaultProfile}\Code Cache", $@"{defaultProfile}\GPUCache",
            $@"{secondProfile}\Cache\Cache_Data", $@"{secondProfile}\Service Worker", $@"{secondProfile}\Code Cache", $@"{secondProfile}\GPUCache",
        ]);
        paths.CookiesDirs.ShouldBe(
        [
            $@"{defaultProfile}\IndexedDB", $@"{defaultProfile}\Network", $@"{defaultProfile}\Local Storage", $@"{defaultProfile}\Session Storage",
            $@"{secondProfile}\IndexedDB", $@"{secondProfile}\Network", $@"{secondProfile}\Local Storage", $@"{secondProfile}\Session Storage",
        ]);
        paths.ExtensionsDirs.ShouldBe([$@"{defaultProfile}\Extensions", $@"{secondProfile}\Extensions"]);
    }

    [Fact]
    public void ResolvePaths_ShouldKeepTheDefaultProfile_WhenTheProfileSearchFails()
    {
        string defaultProfile = $@"{Profile}\Default";
        _doubles.FileSystem.DirectoryExists(defaultProfile).Returns(true);
        _doubles.FileSystem.GetDirectories(Arg.Any<string>(), Arg.Any<string>()).Throws(new DirectoryNotFoundException());

        BrowserPaths paths = CreateChrome().ResolvePaths();

        paths.ExtensionsDirs.ShouldBe([$@"{defaultProfile}\Extensions"]);
        paths.CacheDirs.Count.ShouldBe(4);
    }

    [Fact]
    public void IsExtensionInstalled_ShouldBeFalse_WhenTheExtensionFolderOfTheDefaultIdIsMissing()
    {
        _doubles.FileSystem.DirectoryExists($@"{Profile}\Default").Returns(true);
        _doubles.FileSystem.GetDirectories(Arg.Any<string>(), Arg.Any<string>()).Returns([]);

        CreateChrome().IsExtensionInstalled().ShouldBeFalse();
    }

    [Fact]
    public void IsExtensionInstalled_ShouldFindAnotherExtension_NextToTheEBesucherExtension()
    {
        _doubles.FileSystem.DirectoryExists($@"{Profile}\Default").Returns(true);
        _doubles.FileSystem.GetDirectories(Arg.Any<string>(), Arg.Any<string>()).Returns([]);
        _doubles.FileSystem.DirectoryExists($@"{Profile}\Default\Extensions\otherextensionid").Returns(true);

        CreateChrome().IsExtensionInstalled("otherextensionid").ShouldBeTrue();
    }

    [Fact]
    public void IsExtensionInstalled_ShouldBeFalse_WhenOnlyTheEBesucherExtensionIsInstalled()
    {
        _doubles.FileSystem.DirectoryExists($@"{Profile}\Default").Returns(true);
        _doubles.FileSystem.GetDirectories(Arg.Any<string>(), Arg.Any<string>()).Returns([]);
        _doubles.FileSystem.DirectoryExists($@"{Profile}\Default\Extensions\{ChromeExtensionId}").Returns(true);

        CreateChrome().IsExtensionInstalled("otherextensionid").ShouldBeFalse();
    }

    [Fact]
    public void IsExtensionInstalled_ShouldFindTheExtension_InASecondProfile()
    {
        _doubles.FileSystem.GetDirectories(Profile, "Profile *").Returns([$@"{Profile}\Profile 1"]);
        _doubles.FileSystem.DirectoryExists($@"{Profile}\Profile 1\Extensions\{ChromeExtensionId}").Returns(true);

        CreateChrome().IsExtensionInstalled().ShouldBeTrue();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    public void IsExtensionInstalled_ShouldCheckTheEBesucherExtension_WhenNoIdIsGiven(string? extensionId)
    {
        _doubles.FileSystem.DirectoryExists($@"{Profile}\Default").Returns(true);
        _doubles.FileSystem.GetDirectories(Arg.Any<string>(), Arg.Any<string>()).Returns([]);
        _doubles.FileSystem.DirectoryExists($@"{Profile}\Default\Extensions\{ChromeExtensionId}").Returns(true);

        CreateChrome().IsExtensionInstalled(extensionId).ShouldBeTrue();
    }

    [Fact]
    public void IsExtensionInstalled_ShouldBeFalse_WhenNoProfileExists()
    {
        _doubles.FileSystem.GetDirectories(Arg.Any<string>(), Arg.Any<string>()).Returns([]);
        _doubles.FileSystem.DirectoryExists(Arg.Is<string>(path => path.EndsWith(ChromeExtensionId, StringComparison.Ordinal))).Returns(true);

        CreateChrome().IsExtensionInstalled().ShouldBeFalse();
    }

    private AdapterChromeBrowserWrapper CreateChrome() => new(
        _doubles.ProcessControl, _doubles.Registry, _doubles.FileSystem, _doubles.ProcessService, _doubles.StoragePaths,
        new FakeLogger<AdapterChromeBrowserWrapper>());

    private void RegisterAllInstallLocations()
    {
        _doubles.Registry.GetSystemValue(@"SOFTWARE\Microsoft\Windows\CurrentVersion\App Paths\chrome.exe", string.Empty).Returns(AppPathsExecutable);
        _doubles.Registry.GetSystemValue(@"SOFTWARE\Clients\StartMenuInternet\Google Chrome\shell\open\command", string.Empty).Returns($"\"{ClientExecutable}\" ");
        _doubles.Registry.GetSystemValue(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\Google Chrome", "InstallLocation").Returns(@"D:\Machine");
        _doubles.Registry.GetSystemValue(@"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall\Google Chrome", "InstallLocation").Returns(@"D:\Wow");
        _doubles.Registry.GetUserValue(@"Software\Microsoft\Windows\CurrentVersion\Uninstall\Google Chrome", "InstallLocation").Returns(@"D:\User");
    }
}
