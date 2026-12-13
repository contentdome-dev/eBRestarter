using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Shouldly;
using eBRestarter.Application.Browsers.ObjectArchetypes.Enums;
using eBRestarter.Application.Browsers.ObjectArchetypes.Models;
using eBRestarter.Application.Browsers.Ports.Inbound;
using eBRestarter.Application.Browsers.UseCases;
using eBRestarter.Application.Platform.Ports.Outbound;
using eBRestarter.Application.Settings.Ports.Inbound;
using eBRestarter.Domain.ValueObjects;
using eBRestarter.Presentation.BehavioralComponents.Providers.Interfaces;
using eBRestarter.Presentation.BehavioralComponents.Services.Interfaces;
using eBRestarter.Presentation.UIStateComponents.ViewModels.Components;
using eBRestarter.XUnit.Test.Shared.TestDoubles;

namespace eBRestarter.XUnit.Test.UnitTests.Presentation;

[Trait("Category", "Unit")]
public sealed class ViewModelInstalledBrowsersTests
{
    private readonly IInboundPortBrowserCatalog _browserCatalog = Substitute.For<IInboundPortBrowserCatalog>();

    public ViewModelInstalledBrowsersTests()
    {
        _browserCatalog.FindBrowsersAsync().Returns(Task.FromResult<IReadOnlyList<BrowserInfo>>(new List<BrowserInfo>
        {
            new() { Type = BrowserType.Chrome, Name = "Google Chrome", IsInstalled = true },
            new() { Type = BrowserType.Firefox, Name = "Mozilla Firefox", IsInstalled = true },
            new() { Type = BrowserType.Edge, Name = "Microsoft Edge", IsInstalled = false },
        }));
    }

    private (ViewModelInstalledBrowsers Sut, IInboundPortSettingsStore Store) Create(string selectedBrowser)
    {
        (Application.Settings.BehavioralComponents.Services.SettingsStoreService? store, InMemoryAppConfigRepository _) = InMemoryAppConfigRepository.CreateStore(
            new AppConfig { Browser = new BrowserSettings { Selected = selectedBrowser } });

        ViewModelInstalledBrowsers sut = new(
            _browserCatalog,
            Substitute.For<IDialogService>(),
            new DownloadBrowserUseCase(
                Substitute.For<IOutboundPortHttpDownload>(),
                Substitute.For<IOutboundPortFileSystem>(),
                NullLogger<DownloadBrowserUseCase>.Instance,
                Substitute.For<IOutboundPortOsAppPathProvider>(),
                Substitute.For<IOutboundPortOsProcessControl>(),
                Substitute.For<IOutboundPortExecutableSignatureVerifier>()),
            Substitute.For<ILocalizationProvider>(),
            NullLoggerFactory.Instance,
            store,
            new ImmediateUiDispatcher());

        return (sut, store);
    }

    private static ViewModelBrowserItem Entry(ViewModelInstalledBrowsers sut, BrowserType type)
    {
        return sut.Browsers.Single(browser => browser.BrowserType == type);
    }

    [Fact]
    public void Load_ShouldMarkTheStoredBrowserAsInUse()
    {
        (ViewModelInstalledBrowsers? sut, IInboundPortSettingsStore _) = Create("Chrome");

        sut.BrowserInUseName.ShouldBe("Google Chrome");
        Entry(sut, BrowserType.Chrome).IsInUse.ShouldBeTrue();
        Entry(sut, BrowserType.Chrome).IsChooseButtonVisible.ShouldBeFalse();
        Entry(sut, BrowserType.Firefox).IsChooseButtonVisible.ShouldBeTrue();
        Entry(sut, BrowserType.Edge).IsChooseButtonVisible.ShouldBeFalse();
        Entry(sut, BrowserType.Edge).IsDownloadOfferVisible.ShouldBeTrue();
    }

    [Fact]
    public void ChoosingAnotherBrowser_ShouldMoveTheInUseMark()
    {
        (ViewModelInstalledBrowsers? sut, IInboundPortSettingsStore? store) = Create("Chrome");

        store.Update(config => config with { Browser = config.Browser with { Selected = "Firefox" } });

        sut.BrowserInUseName.ShouldBe("Mozilla Firefox");
        Entry(sut, BrowserType.Chrome).IsInUse.ShouldBeFalse();
        Entry(sut, BrowserType.Firefox).IsInUse.ShouldBeTrue();
    }

    [Fact]
    public void StoredBrowserNotInstalled_ShouldShowNoBrowserInUse()
    {
        (ViewModelInstalledBrowsers? sut, IInboundPortSettingsStore _) = Create("Edge");

        sut.HasBrowserInUse.ShouldBeFalse();
        Entry(sut, BrowserType.Edge).IsInUse.ShouldBeFalse();
    }
}
