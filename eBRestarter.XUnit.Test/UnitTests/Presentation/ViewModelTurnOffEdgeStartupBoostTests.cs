using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Shouldly;
using eBRestarter.Application.Browsers.ObjectArchetypes.Enums;
using eBRestarter.Application.Browsers.Ports.Outbound;
using eBRestarter.Application.Browsers.UseCases;
using eBRestarter.Application.SystemInfo.Ports.Outbound;
using eBRestarter.Presentation.BehavioralComponents.Providers.Interfaces;
using eBRestarter.Presentation.BehavioralComponents.Services.Interfaces;
using eBRestarter.Presentation.ObjectArchetypes.Enums;
using eBRestarter.Presentation.UIStateComponents.ViewModels.Dialogs;

namespace eBRestarter.XUnit.Test.UnitTests.Presentation;

[Trait("Category", "Unit")]
public sealed class ViewModelTurnOffEdgeStartupBoostTests
{
    private readonly IOutboundPortBrowserFactory _browserFactory = Substitute.For<IOutboundPortBrowserFactory>();
    private readonly IClipboardService _clipboard = Substitute.For<IClipboardService>();
    private readonly ILocalizationProvider _localization = Substitute.For<ILocalizationProvider>();

    public ViewModelTurnOffEdgeStartupBoostTests()
    {
        _localization.RetrieveString("StartupBoostDialog_CopyMessage").Returns("Link copied!");
        _localization.RetrieveString("Addon_BrowserNotInstalled").Returns("{0} is not installed");
    }

    private ViewModelTurnOffEdgeStartupBoost Create(bool isEdgeInstalled)
    {
        _browserFactory.Create(BrowserType.Edge).IsInstalled.Returns(isEdgeInstalled);

        return new ViewModelTurnOffEdgeStartupBoost(
            _clipboard,
            _localization,
            new ToggleEdgeStartupBoostUseCase(
                _browserFactory,
                NullLogger<ToggleEdgeStartupBoostUseCase>.Instance,
                Substitute.For<IOutboundPortBrowserConfigRepository>(),
                Substitute.For<IOutboundPortSystemInfoProvider>()));
    }

    [Fact]
    public void CopyLink_ShouldCopyTheLinkAndConfirmItInTheOpenDialog()
    {
        _clipboard.TrySetText(Arg.Any<string>()).Returns(true);
        ViewModelTurnOffEdgeStartupBoost sut = Create(isEdgeInstalled: true);

        sut.CopyLinkCommand.Execute(null);

        _clipboard.Received(1).TrySetText("edge://settings/?search=Startup-Boost");
        sut.IsInfoBarOpen.ShouldBeTrue();
        sut.InfoBarSeverity.ShouldBe(NoticeSeverity.Success);
        sut.InfoBarMessage.ShouldBe("Link copied!");
    }

    [Fact]
    public void CopyLink_ShouldOnlyShowAnError_WhenEdgeIsNotInstalled()
    {
        ViewModelTurnOffEdgeStartupBoost sut = Create(isEdgeInstalled: false);

        sut.CopyLinkCommand.Execute(null);

        _clipboard.DidNotReceiveWithAnyArgs().TrySetText(default!);
        sut.IsInfoBarOpen.ShouldBeTrue();
        sut.InfoBarSeverity.ShouldBe(NoticeSeverity.Error);
        sut.InfoBarMessage.ShouldBe("Microsoft Edge is not installed");
    }

    [Fact]
    public void CopyLink_ShouldShowAnError_WhenTheClipboardStaysBusy()
    {
        _clipboard.TrySetText(Arg.Any<string>()).Returns(false);
        _localization.RetrieveString("General_CopyFailed").Returns("Copy failed");
        ViewModelTurnOffEdgeStartupBoost sut = Create(isEdgeInstalled: true);

        sut.CopyLinkCommand.Execute(null);

        sut.IsInfoBarOpen.ShouldBeTrue();
        sut.InfoBarSeverity.ShouldBe(NoticeSeverity.Error);
        sut.InfoBarMessage.ShouldBe("Copy failed");
    }
}
