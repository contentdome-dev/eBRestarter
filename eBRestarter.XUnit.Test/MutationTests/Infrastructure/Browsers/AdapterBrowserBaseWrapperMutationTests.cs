using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Testing;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Shouldly;
using eBRestarter.Application.Browsers.ObjectArchetypes.DTOs;
using eBRestarter.Application.Browsers.ObjectArchetypes.Enums;
using eBRestarter.Application.Platform.Ports.Outbound;
using eBRestarter.Infrastructure.Browsers.Adapters.Outbound;
using eBRestarter.Infrastructure.Browsers.BehavioralComponents.Services;
using eBRestarter.Infrastructure.Browsers.ObjectArchetypes.Models;
using eBRestarter.XUnit.Test.UnitTests.Infrastructure.Browsers;
using eBRestarter.Infrastructure.Browsers.Adapters.Outbound.Chromium;

namespace eBRestarter.XUnit.Test.MutationTests.Infrastructure.Browsers;

/// <summary>
/// Exercised through Chrome; registry, file system and process control are substitutes, so nothing is started.
/// </summary>
[Trait("Category", "Mutation")]
public sealed class AdapterBrowserBaseWrapperMutationTests
{
    private const string Executable = @"C:\PF\Google\Chrome\Application\chrome.exe";
    private const string VersionKey = @"Software\Google\Chrome\BLBeacon";

    private readonly BrowserTestDoubles _doubles = new();
    private readonly FakeLogger<AdapterChromeBrowserWrapper> _logger = new();

    public AdapterBrowserBaseWrapperMutationTests()
    {
        _doubles.FileSystem.ResolveEnvironmentPath("ProgramFiles").Returns(@"C:\PF");
    }

    [Fact]
    public void BrowserVersion_ShouldPreferTheVersionValue()
    {
        _doubles.Registry.GetUserValue(VersionKey, "version").Returns("120.0.1 (Official Build)");
        _doubles.Registry.GetUserValue(VersionKey, "CurrentVersion").Returns("99.0");

        CreateChrome().BrowserVersion.ShouldBe("120.0.1");
    }

    [Fact]
    public void BrowserVersion_ShouldFallBackToTheCurrentVersionValue()
    {
        _doubles.Registry.GetUserValue(VersionKey, "CurrentVersion").Returns("99.0.1");

        CreateChrome().BrowserVersion.ShouldBe("99.0.1");
    }

    [Fact]
    public void BrowserVersion_ShouldBeUnknown_WhenNoVersionIsRegistered()
    {
        CreateChrome().BrowserVersion.ShouldBe("Unknown");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Start_ShouldThrowArgumentException_WhenTheUrlIsMissing(string? url)
    {
        _doubles.FileSystem.FileExists(Executable).Returns(true);

        Should.Throw<ArgumentException>(() => CreateChrome().Start(url!));
        _doubles.ProcessControl.DidNotReceiveWithAnyArgs().OpenUrlInBrowser(default!, default!);
    }

    [Fact]
    public void Start_ShouldReturnFalse_WhenTheBrowserCannotBeStarted()
    {
        _doubles.FileSystem.FileExists(Executable).Returns(true);
        _doubles.ProcessControl.When(control => control.OpenUrlInBrowser(Arg.Any<string>(), Arg.Any<string>())).Throw(new InvalidOperationException("blocked"));

        CreateChrome().Start("https://example.com").ShouldBeFalse();
    }

    [Fact]
    public void IsRunning_ShouldCountAnUnknownStateAsRunning()
    {
        _doubles.ProcessService.FindProfileProcesses(Arg.Any<string>(), Arg.Any<string>()).Returns((IReadOnlyList<int>?)null);

        CreateChrome().IsRunning.ShouldBeTrue();
    }

    [Fact]
    public async Task CloseAsync_ShouldCloseNothing_WhenTheProcessesCannotBeListed()
    {
        _doubles.ProcessService.FindProfileProcesses(Arg.Any<string>(), Arg.Any<string>()).Returns((IReadOnlyList<int>?)null);

        await CreateChrome().CloseAsync(TestContext.Current.CancellationToken);

        await _doubles.ProcessService.DidNotReceiveWithAnyArgs().CloseAsync(default!, default, default);
    }

    [Fact]
    public void Start_ShouldReturnFalse_WhenWindowsRefusesToStartTheBrowser()
    {
        _doubles.FileSystem.FileExists(Executable).Returns(true);
        _doubles.ProcessControl.OpenUrlInBrowser(Arg.Any<string>(), Arg.Any<string>()).Returns(false);

        CreateChrome().Start("https://example.com").ShouldBeFalse();
    }

    [Fact]
    public void Start_ShouldReturnTrue_WhenWindowsStartedTheBrowser()
    {
        _doubles.FileSystem.FileExists(Executable).Returns(true);

        CreateChrome().Start("https://example.com").ShouldBeTrue();
    }

    [Fact]
    public void Start_ShouldTrimAndQuoteTheUrl()
    {
        _doubles.FileSystem.FileExists(Executable).Returns(true);

        CreateChrome().Start("  https://example.com/path  ");

        _doubles.ProcessControl.Received(1).OpenUrlInBrowser(Executable, Arg.Is<string>(arguments => arguments.EndsWith(" \"https://example.com/path\"", StringComparison.Ordinal)));
    }

    [Fact]
    public void Start_ShouldNotCreateTheProfileDirectory_WhenItExists()
    {
        _doubles.FileSystem.FileExists(Executable).Returns(true);
        _doubles.FileSystem.DirectoryExists(BrowserTestDoubles.ProfileOf(BrowserType.Chrome)).Returns(true);

        CreateChrome().Start("https://example.com");

        _doubles.FileSystem.DidNotReceiveWithAnyArgs().CreateDirectory(default!);
    }

    [Fact]
    public void Start_ShouldNotWriteTheEBesucherUsernameToTheLog()
    {
        _doubles.FileSystem.FileExists(Executable).Returns(true);

        CreateChrome().Start("https://www.ebesucher.de/surfbar/SecretSurfer42");

        IReadOnlyList<FakeLogRecord> records = _logger.Collector.GetSnapshot();
        records.ShouldNotBeEmpty();
        records.ShouldAllBe(record => !record.Message.Contains("SecretSurfer42", StringComparison.OrdinalIgnoreCase));
        records.SelectMany(record => record.StructuredState ?? [])
            .ShouldAllBe(pair => pair.Value == null || !pair.Value.Contains("SecretSurfer42", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void AddPathFromUninstallKey_ShouldThrowArgumentNullException_WhenTheListIsNull()
    {
        UninstallKeyBrowser sut = new(_doubles);

        Should.Throw<ArgumentNullException>(() => sut.AddFromUninstallKey(null!));
    }

    [Fact]
    public void AddPathFromUninstallKey_ShouldIgnoreAnEmptyInstallLocation()
    {
        _doubles.Registry.GetSystemValue(@"SOFTWARE\Test", "InstallLocation").Returns(string.Empty);
        UninstallKeyBrowser sut = new(_doubles);
        List<string> paths = [];

        sut.AddFromUninstallKey(paths);

        paths.ShouldBeEmpty();
    }

    private AdapterChromeBrowserWrapper CreateChrome() => new(
        _doubles.ProcessControl, _doubles.Registry, _doubles.FileSystem, _doubles.ProcessService, _doubles.StoragePaths, _logger);

    private sealed class UninstallKeyBrowser
        : AdapterBrowserBaseWrapper
    {
        private static readonly BrowserDescriptor Descriptor = new()
        {
            Type = BrowserType.Edge,
            DisplayName = "Test",
            IconPath = string.Empty,
            DownloadUrl = string.Empty,
            ExtensionInstallUrl = string.Empty,
            ProcessName = "test",
            RegistryKeyVersion = @"Software\Test"
        };

        public UninstallKeyBrowser(BrowserTestDoubles doubles)
            : base(doubles.ProcessControl, doubles.Registry, doubles.FileSystem, doubles.ProcessService, doubles.StoragePaths, Substitute.For<ILogger>(), Descriptor)
        {
        }

        protected override List<string> RetrieveExecutablePaths() => [];

        public void AddFromUninstallKey(List<string> paths)
        {
            AddPathFromUninstallKey(paths, @"SOFTWARE\Test", "test.exe", isHklm: true);
        }

        public override bool IsExtensionInstalled(string? extensionId = null) => false;

        public override BrowserPaths ResolvePaths() => new([], [], []);

        protected override string BuildStartArguments(string profileDirectory, string quotedUrl) => quotedUrl;
    }
}
