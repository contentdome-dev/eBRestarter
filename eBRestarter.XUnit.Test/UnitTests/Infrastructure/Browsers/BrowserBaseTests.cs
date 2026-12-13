using Microsoft.Extensions.Logging;
using NSubstitute;
using Shouldly;
using eBRestarter.Application.Browsers.ObjectArchetypes.DTOs;
using eBRestarter.Application.Browsers.ObjectArchetypes.Enums;
using eBRestarter.Application.Platform.Ports.Outbound;
using eBRestarter.Infrastructure.Browsers.Adapters.Outbound;
using eBRestarter.Infrastructure.Browsers.BehavioralComponents.Services;
using eBRestarter.Infrastructure.Browsers.ObjectArchetypes.Models;

namespace eBRestarter.XUnit.Test.UnitTests.Infrastructure.Browsers;

[Trait("Category", "Unit")]
public class BrowserBaseTests
{
    private const string ExecutablePath = @"C:\FakePath\browser.exe";

    private readonly BrowserTestDoubles _doubles = new();

    private sealed class TestDummyBrowser
        : AdapterBrowserBaseWrapper
    {
        private static readonly BrowserDescriptor Descriptor = new()
        {
            Type = BrowserType.Firefox,
            DisplayName = "TestBrowser",
            IconPath = string.Empty,
            DownloadUrl = string.Empty,
            ExtensionInstallUrl = string.Empty,
            ProcessName = "testbrowser",
            RegistryKeyVersion = @"Software\Test"
        };

        public TestDummyBrowser(
            IOutboundPortOsProcessControl processControl,
            IOutboundPortSystemConfigurationRepository registry,
            IOutboundPortFileSystem fileSystem,
            IBrowserProcessService processService,
            IOutboundPortOsAppPathProvider storagePaths)
            : base(processControl, registry, fileSystem, processService, storagePaths, Substitute.For<ILogger>(), Descriptor)
        {
        }

        protected override List<string> RetrieveExecutablePaths() => [ExecutablePath];

        public override bool IsExtensionInstalled(string? extensionId = null) => false;

        public override BrowserPaths ResolvePaths() => new([], [], []);

        protected override string BuildStartArguments(string profileDirectory, string quotedUrl) =>
            $"--profile=\"{profileDirectory}\" {quotedUrl}";

        public string ExposeCleanVersionString(string? raw) => CleanVersionString(raw);
    }

    private TestDummyBrowser CreateSut() =>
        new(_doubles.ProcessControl, _doubles.Registry, _doubles.FileSystem, _doubles.ProcessService, _doubles.StoragePaths);

    [Theory]
    [InlineData("120.0.1 (x64 de)", "120.0.1")]
    [InlineData("121.0.6167.161 (Official Build) (64-bit)", "121.0.6167.161")]
    [InlineData("  115.0.3  ", "115.0.3")]
    [InlineData("10.0", "10.0")]
    [InlineData(null, "Unknown")]
    [InlineData("", "Unknown")]
    public void CleanVersionString_ShouldExtractVersionNumberCorrectly(string? rawVersion, string expectedResult)
    {
        string result = CreateSut().ExposeCleanVersionString(rawVersion);

        result.ShouldBe(expectedResult);
    }

    [Fact]
    public void Start_ShouldLaunchExecutableWithDedicatedProfile()
    {
        _doubles.FileSystem.FileExists(ExecutablePath).Returns(true);
        string profile = BrowserTestDoubles.ProfileOf(BrowserType.Firefox);

        bool started = CreateSut().Start("https://www.ebesucher.com/surfbar/test");

        started.ShouldBeTrue();
        _doubles.ProcessControl.Received(1).OpenUrlInBrowser(
            ExecutablePath,
            $"--profile=\"{profile}\" \"https://www.ebesucher.com/surfbar/test\"");
    }

    [Fact]
    public void Start_ShouldCreateProfileDirectory_WhenItDoesNotExist()
    {
        _doubles.FileSystem.FileExists(ExecutablePath).Returns(true);
        _doubles.FileSystem.DirectoryExists(Arg.Any<string>()).Returns(false);

        CreateSut().Start("https://test.com");

        _doubles.FileSystem.Received(1).CreateDirectory(BrowserTestDoubles.ProfileOf(BrowserType.Firefox));
    }

    [Fact]
    public void Start_ShouldNotLaunch_WhenExecutableIsNotFound()
    {
        _doubles.FileSystem.FileExists(Arg.Any<string>()).Returns(false);

        bool started = CreateSut().Start("https://test.com");

        started.ShouldBeFalse();
        _doubles.ProcessControl.DidNotReceive().OpenUrlInBrowser(Arg.Any<string>(), Arg.Any<string>());
    }

    [Fact]
    public async Task CloseAsync_ShouldCloseOnlyTheProcessesOfTheDedicatedProfile()
    {
        string profile = BrowserTestDoubles.ProfileOf(BrowserType.Firefox);
        IReadOnlyList<int> profileProcesses = new List<int> { 42, 43 };
        _doubles.ProcessService.FindProfileProcesses("testbrowser.exe", profile).Returns(profileProcesses);

        await CreateSut().CloseAsync(TestContext.Current.CancellationToken);

        await _doubles.ProcessService.Received(1).CloseAsync(profileProcesses, Arg.Any<TimeSpan>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CloseAsync_ShouldDoNothing_WhenNoProfileProcessRuns()
    {
        await CreateSut().CloseAsync(TestContext.Current.CancellationToken);

        await _doubles.ProcessService.DidNotReceive().CloseAsync(Arg.Any<IReadOnlyList<int>>(), Arg.Any<TimeSpan>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public void IsRunning_ShouldReflectProcessesOfTheDedicatedProfile()
    {
        TestDummyBrowser sut = CreateSut();
        sut.IsRunning.ShouldBeFalse();

        _doubles.ProcessService
            .FindProfileProcesses("testbrowser.exe", BrowserTestDoubles.ProfileOf(BrowserType.Firefox))
            .Returns(new List<int> { 7 });

        sut.IsRunning.ShouldBeTrue();
    }
}
