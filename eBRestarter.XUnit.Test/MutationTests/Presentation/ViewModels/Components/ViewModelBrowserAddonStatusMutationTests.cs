using System.Globalization;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Shouldly;
using eBRestarter.Application.Browsers.ObjectArchetypes.DTOs;
using eBRestarter.Application.Browsers.ObjectArchetypes.Enums;
using eBRestarter.Application.Browsers.ObjectArchetypes.Models;
using eBRestarter.Application.Browsers.Ports.Inbound;
using eBRestarter.Presentation.BehavioralComponents.Providers.Interfaces;
using eBRestarter.Presentation.UIStateComponents.ViewModels.Components;
using eBRestarter.XUnit.Test.MutationTests.Presentation.TestDoubles;

namespace eBRestarter.XUnit.Test.MutationTests.Presentation.ViewModels.Components;

[Trait("Category", "Mutation")]
public sealed class ViewModelBrowserAddonStatusMutationTests
{
    private readonly IInboundPortBrowserCatalog _browserCatalog = Substitute.For<IInboundPortBrowserCatalog>();
    private readonly QueueingUiDispatcher _dispatcher = new();
    private readonly ILocalizationProvider _localization = Substitute.For<ILocalizationProvider>();

    public ViewModelBrowserAddonStatusMutationTests()
    {
        _localization.RetrieveString(Arg.Any<string>()).Returns(call => call.Arg<string>());
        _localization.RetrieveString("Addon_BrowserInstalled").Returns("{0} is installed");
        _localization.RetrieveString("Addon_BrowserNotInstalled").Returns("{0} is missing");
        _browserCatalog.Describe(BrowserType.Firefox).Returns(new BrowserInfo { Name = "Mozilla Firefox", IconPath = "firefox.png" });
    }

    private ViewModelBrowserAddonStatus Create(BrowserAddonState state)
    {
        _browserCatalog.RetrieveAddonState(BrowserType.Firefox).Returns(state);

        return new ViewModelBrowserAddonStatus(BrowserType.Firefox, _browserCatalog, _localization, NullLogger<ViewModelBrowserAddonStatus>.Instance, _dispatcher);
    }

    private async Task<ViewModelBrowserAddonStatus> CreateRefreshedAsync(BrowserAddonState state)
    {
        ViewModelBrowserAddonStatus sut = Create(state);
        await _dispatcher.RunNextAsync();
        return sut;
    }

    [Fact]
    public void Constructor_ShouldShowTheBrowserAndThatTheCheckIsRunning()
    {
        ViewModelBrowserAddonStatus sut = Create(new BrowserAddonState(IsBrowserInstalled: true, IsAddonInstalled: true));

        sut.BrowserName.ShouldBe("Mozilla Firefox");
        sut.IconPath.ShouldBe("firefox.png");
        sut.AddonStatusColor.ShouldBe("#8A8A8A");
        sut.AddonStatusIcon.ShouldBe("?");
        sut.InstallStatusColor.ShouldBe("#6E6E6E");
        sut.AddonStatusText.ShouldBe("Addon_StatusChecking");
        sut.InstallStatusText.ShouldBe("Addon_StatusChecking");
        sut.ButtonText.ShouldBe("Addon_Loading");
        sut.IsButtonEnabled.ShouldBeFalse();
    }

    [Fact]
    public async Task Refresh_ShouldDisableTheStoreButton_WhenTheBrowserIsMissing()
    {
        ViewModelBrowserAddonStatus sut = await CreateRefreshedAsync(new BrowserAddonState(IsBrowserInstalled: false, IsAddonInstalled: false));

        sut.InstallStatusText.ShouldBe(string.Format(CultureInfo.CurrentCulture, "{0} is missing", "Mozilla Firefox"));
        sut.InstallStatusColor.ShouldBe("#BA224D");
        sut.AddonStatusText.ShouldBe("-");
        sut.AddonStatusIcon.ShouldBeEmpty();
        sut.AddonStatusColor.ShouldBe("#8A8A8A");
        sut.IsButtonEnabled.ShouldBeFalse();
        sut.ButtonText.ShouldBe("Addon_BtnBrowserMissing");
    }

    [Fact]
    public async Task Refresh_ShouldOfferToManageAnInstalledAddon()
    {
        ViewModelBrowserAddonStatus sut = await CreateRefreshedAsync(new BrowserAddonState(IsBrowserInstalled: true, IsAddonInstalled: true));

        sut.InstallStatusText.ShouldBe(string.Format(CultureInfo.CurrentCulture, "{0} is installed", "Mozilla Firefox"));
        sut.InstallStatusColor.ShouldBe("#2e7d32");
        sut.IsButtonEnabled.ShouldBeTrue();
        sut.AddonStatusText.ShouldBe("Addon_ExtensionInstalled");
        sut.AddonStatusIcon.ShouldBe("✓");
        sut.AddonStatusColor.ShouldBe("#7ED422");
        sut.ButtonText.ShouldBe("Addon_BtnManage");
    }

    [Fact]
    public async Task Refresh_ShouldOfferToInstallAMissingAddon()
    {
        ViewModelBrowserAddonStatus sut = await CreateRefreshedAsync(new BrowserAddonState(IsBrowserInstalled: true, IsAddonInstalled: false));

        sut.IsButtonEnabled.ShouldBeTrue();
        sut.AddonStatusText.ShouldBe("Addon_ExtensionNotInstalled");
        sut.AddonStatusIcon.ShouldBe("✗");
        sut.AddonStatusColor.ShouldBe("#E40E87");
        sut.ButtonText.ShouldBe("Addon_BtnInstall");
    }

    [Fact]
    public async Task Refresh_ShouldKeepTheCheckingState_WhenTheProbeFails()
    {
        _browserCatalog.RetrieveAddonState(BrowserType.Firefox).Returns(_ => throw new InvalidOperationException("profile locked"));
        ViewModelBrowserAddonStatus sut = new(BrowserType.Firefox, _browserCatalog, _localization, NullLogger<ViewModelBrowserAddonStatus>.Instance, _dispatcher);

        await sut.RefreshStatusAsync();

        sut.AddonStatusText.ShouldBe("Addon_StatusChecking");
        sut.ButtonText.ShouldBe("Addon_Loading");
    }

    [Fact]
    public void OpenStore_ShouldOpenTheAddonStoreOfTheBrowser()
    {
        ViewModelBrowserAddonStatus sut = Create(new BrowserAddonState(IsBrowserInstalled: true, IsAddonInstalled: false));

        sut.OpenStoreCommand.Execute(null);

        _browserCatalog.Received(1).OpenAddonStore(BrowserType.Firefox);
    }
}
