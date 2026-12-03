using NSubstitute;
using Shouldly;
using eBRestarter.Core.Application.Browsers.BehavioralComponents.Services;
using eBRestarter.Core.Application.Browsers.ObjectArchetypes.DTOs;
using eBRestarter.Core.Application.Browsers.ObjectArchetypes.Enums;
using eBRestarter.Core.Application.Browsers.Ports.Outbound;
using eBRestarter.Core.Application.Platform.Ports.Outbound;
using eBRestarter.Core.Domain.ValueObjects;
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
        var (store, _) = InMemoryAppConfigRepository.CreateStore(new AppConfig { Username = "TestUser" });

        _sut = new TabRestarterExtensionService(_deployment, _pathProvider, _configRepository, _fileSystem, _processControl, store);
    }

    [Fact]
    public void SaveSettings_ShouldStoreTheSurfbarOfTheConfiguredUser()
    {
        var expected = new TabRestarterSettings(TabRestarterLanguage.English, "https://www.ebesucher.de/surfbar/TestUser", TimeSpan.FromMinutes(2));

        var settings = _sut.SaveSettings(TabRestarterLanguage.English, TimeSpan.FromMinutes(2));

        settings.ShouldBe(expected);
        _configRepository.Received(1).Save(expected);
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
        var stored = new TabRestarterSettings(TabRestarterLanguage.German, "https://www.ebesucher.de/surfbar/TestUser", TimeSpan.FromSeconds(90));
        _configRepository.Load().Returns(stored);

        _sut.EnsureDeployed();

        _deployment.Received(1).EnsureExtensionIsDeployed();
        _sut.LoadSettings().ShouldBe(stored);
    }
}
