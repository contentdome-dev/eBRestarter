using NSubstitute;
using Shouldly;
using eBRestarter.Application.Browsers.BehavioralComponents.Services;
using eBRestarter.Application.Browsers.ObjectArchetypes.DTOs;
using eBRestarter.Application.Browsers.ObjectArchetypes.Enums;
using eBRestarter.Application.Browsers.ObjectArchetypes.Models;
using eBRestarter.Application.Browsers.Ports.Outbound;
using eBRestarter.Application.Settings.BehavioralComponents.Services;
using eBRestarter.XUnit.Test.Shared.TestDoubles;

namespace eBRestarter.XUnit.Test.MutationTests.Core.Application.Browsers;

/// <summary>
/// Browser discovery and the browsers are substitutes, so no browser is searched for or started.
/// </summary>
[Trait("Category", "Mutation")]
public sealed class BrowserCatalogServiceMutationTests
{
    private const string AddonStoreUrl = "https://addons.example.test/ebesucher";

    private readonly IOutboundPortBrowser _browser = Substitute.For<IOutboundPortBrowser>();
    private readonly IOutboundPortBrowserDiscoveryProvider _discovery = Substitute.For<IOutboundPortBrowserDiscoveryProvider>();
    private readonly IOutboundPortBrowserFactory _browserFactory = Substitute.For<IOutboundPortBrowserFactory>();
    private readonly SettingsStoreService _settings;
    private readonly BrowserCatalogService _sut;

    public BrowserCatalogServiceMutationTests()
    {
        _browserFactory.Create(Arg.Any<BrowserType>()).Returns(_browser);
        (_settings, _) = InMemoryAppConfigRepository.CreateStore();
        _sut = new BrowserCatalogService(_discovery, _browserFactory, _settings);
    }

    [Fact]
    public async Task FindBrowsersAsync_ShouldReturnTheDiscoveredBrowsers()
    {
        BrowserInfo[] discovered =
        [
            new() { Type = BrowserType.Firefox, Name = "Firefox", IsInstalled = true },
            new() { Type = BrowserType.Chrome, Name = "Chrome", IsInstalled = true },
        ];
        _discovery.FindInstalledBrowsersAsync().Returns(discovered);

        IReadOnlyList<BrowserInfo> browsers = await _sut.FindBrowsersAsync();

        browsers.ShouldBe(discovered);
    }

    [Fact]
    public void Describe_ShouldCopyNameIconAndDownloadUrlOfTheBrowser()
    {
        _browser.DisplayName.Returns("Mozilla Firefox");
        _browser.IconPath.Returns("firefox.png");
        _browser.DownloadUrl.Returns("https://download.example.test/firefox");

        BrowserInfo info = _sut.Describe(BrowserType.Firefox);

        info.Type.ShouldBe(BrowserType.Firefox);
        info.Name.ShouldBe("Mozilla Firefox");
        info.IconPath.ShouldBe("firefox.png");
        info.DownloadUrl.ShouldBe("https://download.example.test/firefox");
        _browserFactory.Received(1).Create(BrowserType.Firefox);
    }

    [Theory]
    [InlineData(false, true, false)]
    [InlineData(false, false, false)]
    [InlineData(true, false, false)]
    [InlineData(true, true, true)]
    public void RetrieveAddonState_ShouldReportTheAddon_OnlyForAnInstalledBrowser(bool browserInstalled, bool extensionFound, bool expectedAddon)
    {
        _browser.IsInstalled.Returns(browserInstalled);
        _browser.IsExtensionInstalled(Arg.Any<string?>()).Returns(extensionFound);

        BrowserAddonState state = _sut.RetrieveAddonState(BrowserType.Chrome);

        state.ShouldBe(new BrowserAddonState(browserInstalled, expectedAddon));
    }

    [Theory]
    [InlineData(true, true)]
    [InlineData(false, false)]
    public void OpenAddonStore_ShouldOpenTheStorePage_WhenTheBrowserHasOne(bool started, bool expected)
    {
        _browser.ExtensionInstallUrl.Returns(AddonStoreUrl);
        _browser.Start(AddonStoreUrl).Returns(started);

        _sut.OpenAddonStore(BrowserType.Edge).ShouldBe(expected);

        _browser.Received(1).Start(AddonStoreUrl);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void OpenAddonStore_ShouldNotStartTheBrowser_WhenThereIsNoStorePage(string storeUrl)
    {
        _browser.ExtensionInstallUrl.Returns(storeUrl);
        _browser.Start(Arg.Any<string>()).Returns(true);

        _sut.OpenAddonStore(BrowserType.Edge).ShouldBeFalse();

        _browser.DidNotReceiveWithAnyArgs().Start(default!);
    }

    [Fact]
    public void SelectBrowser_ShouldStoreTheBrowserName()
    {
        _sut.SelectBrowser(BrowserType.Vivaldi);

        _settings.Current.Browser.Selected.ShouldBe("Vivaldi");
    }
}
