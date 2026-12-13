using Microsoft.Extensions.Logging.Testing;
using NSubstitute;
using Shouldly;
using eBRestarter.Application.Browsers.ObjectArchetypes.Enums;
using eBRestarter.XUnit.Test.UnitTests.Infrastructure.Browsers;
using eBRestarter.Infrastructure.Browsers.Adapters.Outbound.Gecko;

namespace eBRestarter.XUnit.Test.MutationTests.Infrastructure.Browsers;

/// <summary>
/// Registry, file system and process control are substitutes, so nothing is started.
/// </summary>
[Trait("Category", "Mutation")]
public sealed class AdapterFirefoxBrowserWrapperMutationTests
{
    private const string AddOnFileName = "{76e6445a-74a5-4c26-9afc-95dae514cb77}.xpi";
    private const string AddOnFolderName = "{76e6445a-74a5-4c26-9afc-95dae514cb77}";
    private const string LocalAppDataExecutable = @"C:\Local\Mozilla Firefox\firefox.exe";
    private const string MachineExecutable = @"D:\Machine\firefox.exe";
    private const string ProgramFilesExecutable = @"C:\PF\Mozilla Firefox\firefox.exe";
    private const string ProgramFilesX86Executable = @"C:\PF86\Mozilla Firefox\firefox.exe";
    private const string RootKey = @"Software\Mozilla\Mozilla Firefox";
    private const string UserExecutable = @"D:\User\firefox.exe";

    private readonly BrowserTestDoubles _doubles = new();

    public AdapterFirefoxBrowserWrapperMutationTests()
    {
        _doubles.FileSystem.ResolveEnvironmentPath("ProgramFiles").Returns(@"C:\PF");
        _doubles.FileSystem.ResolveEnvironmentPath("ProgramFiles(x86)").Returns(@"C:\PF86");
        _doubles.FileSystem.ResolveEnvironmentPath("LocalAppData").Returns(@"C:\Local");
    }

    private static string Extensions => $@"{BrowserTestDoubles.ProfileOf(BrowserType.Firefox)}\extensions";

    public static TheoryData<string> ExecutableCandidates => new()
    {
        UserExecutable,
        MachineExecutable,
        ProgramFilesExecutable,
        ProgramFilesX86Executable,
        LocalAppDataExecutable,
    };

    [Theory]
    [MemberData(nameof(ExecutableCandidates))]
    public void Start_ShouldFindTheExecutable_WhenOnlyThisCandidateExists(string candidate)
    {
        RegisterUserAndMachineInstallations();
        _doubles.FileSystem.FileExists(candidate).Returns(true);
        AdapterFirefoxBrowserWrapper sut = CreateFirefox();

        bool started = sut.Start("https://example.com");

        started.ShouldBeTrue();
        sut.IsInstalled.ShouldBeTrue();
        _doubles.ProcessControl.Received(1).OpenUrlInBrowser(candidate, Arg.Any<string>());
    }

    [Fact]
    public void Start_ShouldPreferTheInstallationOfTheUser_WhenEveryCandidateExists()
    {
        RegisterUserAndMachineInstallations();
        _doubles.FileSystem.FileExists(Arg.Any<string>()).Returns(true);

        CreateFirefox().Start("https://example.com");

        _doubles.ProcessControl.Received(1).OpenUrlInBrowser(UserExecutable, Arg.Any<string>());
    }

    [Fact]
    public void Start_ShouldFallBackToProgramFiles_WhenTheRegistryKnowsNoInstallation()
    {
        _doubles.FileSystem.FileExists(Arg.Any<string>()).Returns(true);

        bool started = CreateFirefox().Start("https://example.com");

        started.ShouldBeTrue();
        _doubles.ProcessControl.Received(1).OpenUrlInBrowser(ProgramFilesExecutable, Arg.Any<string>());
    }

    [Fact]
    public void IsExtensionInstalled_ShouldBeFalse_WhenTheExtensionsFolderIsMissing()
    {
        _doubles.FileSystem.FileExists($@"{Extensions}\{AddOnFileName}").Returns(true);
        _doubles.FileSystem.DirectoryExists($@"{Extensions}\{AddOnFolderName}").Returns(true);

        CreateFirefox().IsExtensionInstalled().ShouldBeFalse();
    }

    [Fact]
    public void IsExtensionInstalled_ShouldBeFalse_WhenTheExtensionsFolderHasNoAddOn()
    {
        _doubles.FileSystem.DirectoryExists(Extensions).Returns(true);

        CreateFirefox().IsExtensionInstalled().ShouldBeFalse();
    }

    [Fact]
    public void IsExtensionInstalled_ShouldLookForTheGivenAddOn()
    {
        _doubles.FileSystem.DirectoryExists(Extensions).Returns(true);
        _doubles.FileSystem.FileExists($@"{Extensions}\other@addon.xpi").Returns(true);
        _doubles.FileSystem.FileExists($@"{Extensions}\{AddOnFileName}").Returns(true);

        AdapterFirefoxBrowserWrapper sut = CreateFirefox();

        sut.IsExtensionInstalled("other@addon.xpi").ShouldBeTrue();
        sut.IsExtensionInstalled("missing@addon.xpi").ShouldBeFalse();
    }

    [Fact]
    public void IsExtensionInstalled_ShouldFindTheExtractedFolderOfTheGivenAddOn()
    {
        _doubles.FileSystem.DirectoryExists(Extensions).Returns(true);
        _doubles.FileSystem.DirectoryExists($@"{Extensions}\other@addon").Returns(true);

        CreateFirefox().IsExtensionInstalled("other@addon.XPI").ShouldBeTrue();
    }

    private AdapterFirefoxBrowserWrapper CreateFirefox() => new(
        _doubles.ProcessControl, _doubles.Registry, _doubles.FileSystem, _doubles.ProcessService, _doubles.StoragePaths,
        new FakeLogger<AdapterFirefoxBrowserWrapper>());

    private void RegisterUserAndMachineInstallations()
    {
        _doubles.Registry.GetUserValue(RootKey, "CurrentVersion").Returns("140.0 (x64 de)");
        _doubles.Registry.GetUserValue($@"{RootKey}\140.0 (x64 de)\Main", "PathToExe").Returns(UserExecutable);
        _doubles.Registry.GetSystemValue(RootKey, "CurrentVersion").Returns("139.0 (x64 en-US)");
        _doubles.Registry.GetSystemValue($@"{RootKey}\139.0 (x64 en-US)\Main", "PathToExe").Returns(MachineExecutable);
    }
}
