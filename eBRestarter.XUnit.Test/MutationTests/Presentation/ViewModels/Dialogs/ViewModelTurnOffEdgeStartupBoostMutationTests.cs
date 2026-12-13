using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using NSubstitute.ClearExtensions;
using NSubstitute.ExceptionExtensions;
using Shouldly;
using eBRestarter.Application.Browsers.ObjectArchetypes.Enums;
using eBRestarter.Application.Browsers.Ports.Outbound;
using eBRestarter.Application.Browsers.UseCases;
using eBRestarter.Application.SystemInfo.Ports.Outbound;
using eBRestarter.Presentation.BehavioralComponents.Providers.Interfaces;
using eBRestarter.Presentation.BehavioralComponents.Services.Interfaces;
using eBRestarter.Presentation.ObjectArchetypes.Enums;
using eBRestarter.Presentation.UIStateComponents.ViewModels.Dialogs;

namespace eBRestarter.XUnit.Test.MutationTests.Presentation.ViewModels.Dialogs;

[Trait("Category", "Mutation")]
public sealed class ViewModelTurnOffEdgeStartupBoostMutationTests
{
    private readonly IOutboundPortBrowserFactory _browserFactory = Substitute.For<IOutboundPortBrowserFactory>();
    private readonly IOutboundPortBrowserConfigRepository _boostSetting = Substitute.For<IOutboundPortBrowserConfigRepository>();
    private readonly ILocalizationProvider _localization = Substitute.For<ILocalizationProvider>();
    private readonly IOutboundPortSystemInfoProvider _systemInfo = Substitute.For<IOutboundPortSystemInfoProvider>();

    public ViewModelTurnOffEdgeStartupBoostMutationTests()
    {
        _localization.RetrieveString(Arg.Any<string>()).Returns(call => call.Arg<string>());
        _browserFactory.Create(BrowserType.Edge).IsInstalled.Returns(true);
    }

    private ViewModelTurnOffEdgeStartupBoost Create()
    {
        return new(
            Substitute.For<IClipboardService>(),
            _localization,
            new ToggleEdgeStartupBoostUseCase(
                _browserFactory,
                NullLogger<ToggleEdgeStartupBoostUseCase>.Instance,
                _boostSetting,
                _systemInfo));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Constructor_ShouldShowTheCurrentStateWithoutChangingIt(bool isEnabled)
    {
        _boostSetting.IsBrowserStartupBoostEnabled().Returns(isEnabled);

        ViewModelTurnOffEdgeStartupBoost sut = Create();

        sut.IsStartupBoostEnabled.ShouldBe(isEnabled);
        _boostSetting.DidNotReceiveWithAnyArgs().SetBrowserStartupBoost(default);
        sut.IsInfoBarOpen.ShouldBeFalse();
        sut.InfoBarTitle.ShouldBeEmpty();
        sut.InfoBarMessage.ShouldBeEmpty();
        sut.InfoBarSeverity.ShouldBe(NoticeSeverity.Informational);
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void Constructor_ShouldTellWhetherTheUserIsAnAdministrator(bool isAdministrator, bool expectedIsNotAdministrator)
    {
        _systemInfo.IsUserAdministrator().Returns(isAdministrator);

        ViewModelTurnOffEdgeStartupBoost sut = Create();

        sut.IsAdministrator.ShouldBe(isAdministrator);
        sut.IsNotAdministrator.ShouldBe(expectedIsNotAdministrator);
    }

    [Theory]
    [InlineData(true, "StartupBoostDialog_SuccessStatus_Activated")]
    [InlineData(false, "StartupBoostDialog_SuccessMessage")]
    public void Toggle_ShouldChangeTheSettingAndConfirmIt(bool enable, string expectedMessage)
    {
        _boostSetting.IsBrowserStartupBoostEnabled().Returns(!enable);
        ViewModelTurnOffEdgeStartupBoost sut = Create();

        sut.IsStartupBoostEnabled = enable;

        _boostSetting.Received(1).SetBrowserStartupBoost(enable);
        sut.IsInfoBarOpen.ShouldBeTrue();
        sut.InfoBarSeverity.ShouldBe(NoticeSeverity.Success);
        sut.InfoBarTitle.ShouldBe("StartupBoostDialog_SuccessTitle");
        sut.InfoBarMessage.ShouldBe(expectedMessage);
    }

    [Fact]
    public void Toggle_ShouldRevertTheSwitchAndShowAnError_WhenTheSettingCannotBeChanged()
    {
        _boostSetting.When(setting => setting.SetBrowserStartupBoost(true)).Throw(new UnauthorizedAccessException("no admin"));
        ViewModelTurnOffEdgeStartupBoost sut = Create();

        sut.IsStartupBoostEnabled = true;

        sut.IsStartupBoostEnabled.ShouldBeFalse();
        _boostSetting.Received(1).SetBrowserStartupBoost(Arg.Any<bool>());
        sut.IsInfoBarOpen.ShouldBeTrue();
        sut.InfoBarSeverity.ShouldBe(NoticeSeverity.Error);
        sut.InfoBarTitle.ShouldBe("StartupBoostDialog_ErrorTitle");
        sut.InfoBarMessage.ShouldBe("StartupBoostDialog_ErrorMessage");
    }

    [Fact]
    public void Toggle_ShouldWorkAgain_AfterAFailedChangeWasReverted()
    {
        _boostSetting.When(setting => setting.SetBrowserStartupBoost(true)).Throw(new UnauthorizedAccessException("no admin"));
        ViewModelTurnOffEdgeStartupBoost sut = Create();
        sut.IsStartupBoostEnabled = true;
        _boostSetting.ClearSubstitute(ClearOptions.CallActions);

        sut.IsStartupBoostEnabled = true;

        sut.IsStartupBoostEnabled.ShouldBeTrue();
        sut.InfoBarSeverity.ShouldBe(NoticeSeverity.Success);
    }

    [Fact]
    public void Toggle_ShouldCloseAnOpenInfoBarBeforeShowingTheNewResult()
    {
        ViewModelTurnOffEdgeStartupBoost sut = Create();
        sut.CopyLinkCommand.Execute(null);
        List<bool> infoBarStates = new();
        sut.PropertyChanged += (_, eventArgs) =>
        {
            if (eventArgs.PropertyName == nameof(ViewModelTurnOffEdgeStartupBoost.IsInfoBarOpen))
            {
                infoBarStates.Add(sut.IsInfoBarOpen);
            }
        };

        sut.IsStartupBoostEnabled = true;

        infoBarStates.ShouldBe(new[] { false, true });
    }
}
