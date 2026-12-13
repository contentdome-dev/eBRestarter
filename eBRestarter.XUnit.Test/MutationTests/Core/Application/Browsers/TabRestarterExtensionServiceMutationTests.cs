using NSubstitute;
using Shouldly;
using eBRestarter.Application.Browsers.BehavioralComponents.Services;
using eBRestarter.Application.Browsers.ObjectArchetypes.DTOs;
using eBRestarter.Application.Browsers.ObjectArchetypes.Enums;
using eBRestarter.Application.Browsers.Ports.Outbound;
using eBRestarter.Application.Platform.Ports.Outbound;
using eBRestarter.Domain.ValueObjects;
using eBRestarter.XUnit.Test.Shared.TestDoubles;

namespace eBRestarter.XUnit.Test.MutationTests.Core.Application.Browsers;

/// <summary>
/// File system, process control and the extension ports are substitutes, so no folder is created or opened.
/// </summary>
[Trait("Category", "Mutation")]
public sealed class TabRestarterExtensionServiceMutationTests
{
    private const string ExtensionFolder = @"C:\Extensions\TabRestarter";

    private readonly IOutboundPortBrowserExtensionDeployment _deployment = Substitute.For<IOutboundPortBrowserExtensionDeployment>();
    private readonly IOutboundPortBrowserExtensionPathProvider _pathProvider = Substitute.For<IOutboundPortBrowserExtensionPathProvider>();
    private readonly IOutboundPortTabRestarterConfigRepository _configRepository = Substitute.For<IOutboundPortTabRestarterConfigRepository>();
    private readonly IOutboundPortFileSystem _fileSystem = Substitute.For<IOutboundPortFileSystem>();
    private readonly IOutboundPortOsProcessControl _processControl = Substitute.For<IOutboundPortOsProcessControl>();
    private readonly TabRestarterExtensionService _sut;

    public TabRestarterExtensionServiceMutationTests()
    {
        _pathProvider.RetrieveExtensionFolderPath().Returns(ExtensionFolder);
        (eBRestarter.Application.Settings.BehavioralComponents.Services.SettingsStoreService? store, InMemoryAppConfigRepository _) = InMemoryAppConfigRepository.CreateStore(new AppConfig { Username = "TestUser" });

        _sut = new TabRestarterExtensionService(_deployment, _pathProvider, _configRepository, _fileSystem, _processControl, store);
    }

    [Fact]
    public void SaveSettings_ShouldStoreTheSurfbarOfTheConfiguredUser()
    {
        TabRestarterSettings expected = new(TabRestarterLanguage.English, "https://www.ebesucher.de/surfbar/TestUser", TimeSpan.FromMinutes(2));

        TabRestarterSettings settings = _sut.SaveSettings(TabRestarterLanguage.English, TimeSpan.FromMinutes(2));

        settings.ShouldBe(expected);
        _configRepository.Received(1).Save(expected);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(TabRestarterSettings.MaximumWaitMinutes)]
    public void SaveSettings_ShouldAcceptTheLimitsOfTheWaitTime(int minutes)
    {
        _sut.SaveSettings(TabRestarterLanguage.German, TimeSpan.FromMinutes(minutes));

        _configRepository.Received(1).Save(Arg.Is<TabRestarterSettings>(settings => settings.WaitTime == TimeSpan.FromMinutes(minutes)));
    }

    public static TheoryData<TimeSpan> WaitTimesOutsideTheLimits => new()
    {
        TimeSpan.FromMinutes(1) - TimeSpan.FromTicks(1),
        TimeSpan.Zero,
        TimeSpan.FromMinutes(-5),
        TimeSpan.FromMinutes(TabRestarterSettings.MaximumWaitMinutes) + TimeSpan.FromTicks(1),
    };

    [Theory]
    [MemberData(nameof(WaitTimesOutsideTheLimits))]
    public void SaveSettings_ShouldThrowArgumentOutOfRangeException_WithoutWriting_WhenTheWaitTimeIsOutsideTheLimits(TimeSpan waitTime)
    {
        ArgumentOutOfRangeException exception = Should.Throw<ArgumentOutOfRangeException>(() => _sut.SaveSettings(TabRestarterLanguage.German, waitTime));

        exception.ParamName.ShouldBe("waitTime");
        _configRepository.DidNotReceiveWithAnyArgs().Save(default!);
    }

    [Fact]
    public void OpenExtensionFolder_ShouldCreateAMissingFolderBeforeOpeningIt()
    {
        _fileSystem.DirectoryExists(ExtensionFolder).Returns(false);

        _sut.OpenExtensionFolder();

        Received.InOrder(() =>
        {
            _fileSystem.CreateDirectory(ExtensionFolder);
            _processControl.OpenDirectoryInFileBrowser(ExtensionFolder);
        });
    }

    [Fact]
    public void OpenExtensionFolder_ShouldOpenAnExistingFolderWithoutCreatingIt()
    {
        _fileSystem.DirectoryExists(ExtensionFolder).Returns(true);

        _sut.OpenExtensionFolder();

        _fileSystem.DidNotReceiveWithAnyArgs().CreateDirectory(default!);
        _processControl.Received(1).OpenDirectoryInFileBrowser(ExtensionFolder);
    }

    [Fact]
    public void EnsureDeployedAndLoadSettings_ShouldUseTheExtensionPorts()
    {
        TabRestarterSettings stored = new(TabRestarterLanguage.German, "https://www.ebesucher.de/surfbar/TestUser", TimeSpan.FromSeconds(90));
        _configRepository.Load().Returns(stored);

        _sut.EnsureDeployed();

        _deployment.Received(1).EnsureExtensionIsDeployed();
        _sut.LoadSettings().ShouldBe(stored);
    }
}
