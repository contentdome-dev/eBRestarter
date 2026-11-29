using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Shouldly;
using eBRestarter.Core.Application.Browsers.ObjectArchetypes.Enums;
using eBRestarter.Core.Application.Browsers.ObjectArchetypes.Models;
using eBRestarter.Core.Application.Browsers.Ports.Inbound;
using eBRestarter.Core.Application.RestartCycle.ObjectArchetypes.DTOs;
using eBRestarter.Core.Application.RestartCycle.ObjectArchetypes.Enums;
using eBRestarter.Core.Application.RestartCycle.Ports.Inbound;
using eBRestarter.Core.Domain.ValueObjects;
using eBRestarter.Presentation.BehavioralComponents.Providers.Interfaces;
using eBRestarter.Presentation.BehavioralComponents.Services.Interfaces;
using eBRestarter.Presentation.ObjectArchetypes.Enums;
using eBRestarter.Presentation.UIStateComponents.ViewModels.Components;
using eBRestarter.XUnit.Test.Shared.TestDoubles;

namespace eBRestarter.XUnit.Test.UnitTests.Presentation;

[Trait("Category", "Unit")]
public sealed class ViewModelRestartTaskTests
{
    private readonly IInboundPortBrowserCatalog _browserCatalog = Substitute.For<IInboundPortBrowserCatalog>();
    private readonly IDialogService _dialogService = Substitute.For<IDialogService>();
    private readonly ILocalizationProvider _localization = Substitute.For<ILocalizationProvider>();
    private readonly IInboundPortRestarterCycleService _cycle = Substitute.For<IInboundPortRestarterCycleService>();
    private readonly IInboundPortRestartTaskDisplayStateHandler _displayState = Substitute.For<IInboundPortRestartTaskDisplayStateHandler>();

    public ViewModelRestartTaskTests()
    {
        _localization.RetrieveString(Arg.Any<string>()).Returns(call => $"{call.Arg<string>()} {{0}}");
        _browserCatalog.FindBrowsersAsync().Returns(Task.FromResult<IReadOnlyList<BrowserInfo>>(new List<BrowserInfo> { new() { Type = BrowserType.Edge, IsInstalled = true } }));
        _displayState.RetrieveCurrentState().Returns(new RestartTaskDisplayState { Username = "SurfUser", SelectedBrowser = "Edge" });
    }

    private ViewModelRestartTask Create(AppConfig? config = null)
    {
        var (store, _) = InMemoryAppConfigRepository.CreateStore(config ?? new AppConfig { Username = "SurfUser" });

        return new ViewModelRestartTask(
            _browserCatalog,
            _dialogService,
            _localization,
            NullLogger<ViewModelRestartTask>.Instance,
            _cycle,
            _displayState,
            store,
            new ImmediateUiDispatcher());
    }

    [Fact]
    public void Constructor_ShouldShowTheConfiguredUserAndBrowser()
    {
        var sut = Create();

        sut.Username.ShouldBe("SurfUser");
        sut.ChosenBrowser.ShouldBe("Edge");
        _cycle.DidNotReceive().StartAsync();
    }

    [Fact]
    public void Constructor_ShouldStartTheCycle_WhenConfiguredToStartWithTheProgram()
    {
        Create(new AppConfig { Username = "SurfUser", Browser = new BrowserSettings { StartBrowserWithProgrammStart = true } });

        _cycle.Received(1).StartAsync();
    }

    [Fact]
    public void Progress_ShouldBeShownAsLocalizedText_IncludingTheNotice()
    {
        var sut = Create();

        _cycle.ProgressChanged += Raise.Event<EventHandler<RestarterCycleProgress>>(
            _cycle, new RestarterCycleProgress(RestartTaskState.Cooldown, 5, CycleNotice.BrowserStartFailed));

        sut.StatusInfoText.ShouldBe("Task_NoticeBrowserStartFailed 5");
        sut.SecondsRemaining.ShouldBe(5);
    }

    [Fact]
    public void IdleProgress_ShouldUncheckTheStartToggle()
    {
        var sut = Create();
        sut.IsActive = true;

        _cycle.ProgressChanged += Raise.Event<EventHandler<RestarterCycleProgress>>(_cycle, new RestarterCycleProgress(RestartTaskState.Idle, 0));

        sut.IsActive.ShouldBeFalse();
    }

    [Fact]
    public async Task StartCommand_ShouldShowAnError_WhenNoUsernameIsConfigured()
    {
        var sut = Create(new AppConfig());

        await sut.ExecuteStartTimerSchedulerCommand.ExecuteAsync(true);

        sut.IsActive.ShouldBeFalse();
        await _dialogService.Received(1).ShowMessageAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<DialogIcon>());
        await _cycle.DidNotReceive().StartAsync();
    }

    [Fact]
    public void Status_ShouldBeStopped_UntilTheCycleStarts()
    {
        var sut = Create();

        sut.StatusSeverity.ShouldBe(NoticeSeverity.Informational);
        sut.StatusLabel.ShouldBe("Task_StateStopped {0}");
    }

    [Theory]
    [InlineData(RestartTaskState.Cooldown, CycleNotice.None, NoticeSeverity.Success)]
    [InlineData(RestartTaskState.Cooldown, CycleNotice.BrowserStartFailed, NoticeSeverity.Warning)]
    [InlineData(RestartTaskState.Idle, CycleNotice.Faulted, NoticeSeverity.Error)]
    [InlineData(RestartTaskState.Idle, CycleNotice.None, NoticeSeverity.Informational)]
    public void Progress_ShouldDeriveTheStatusFromStateAndNotice(RestartTaskState state, CycleNotice notice, NoticeSeverity expectedSeverity)
    {
        var sut = Create();
        sut.IsActive = true;

        RaiseProgress(new RestarterCycleProgress(state, 30, notice));

        sut.StatusSeverity.ShouldBe(expectedSeverity);
    }

    [Fact]
    public void Progress_ShouldMeasureTheElapsedPartOfThePhase()
    {
        var sut = Create();

        RaiseProgress(new RestarterCycleProgress(RestartTaskState.Cooldown, 100));
        RaiseProgress(new RestarterCycleProgress(RestartTaskState.Cooldown, 25));

        sut.PhaseProgress.ShouldBe(75);
    }

    [Fact]
    public void Progress_ShouldStartAtZero_WhenTheNextPhaseBegins()
    {
        var sut = Create();
        RaiseProgress(new RestarterCycleProgress(RestartTaskState.Cooldown, 100));
        RaiseProgress(new RestarterCycleProgress(RestartTaskState.Cooldown, 10));

        RaiseProgress(new RestarterCycleProgress(RestartTaskState.Running, 40));

        sut.PhaseProgress.ShouldBe(0);
    }

    [Fact]
    public void CleaningProgress_ShouldFollowTheCompletedSteps()
    {
        var sut = Create();

        RaiseProgress(new RestarterCycleProgress(RestartTaskState.Cleaning, 0, CycleNotice.None, CleanupCompletedSteps: 1, CleanupTotalSteps: 4));

        sut.PhaseProgress.ShouldBe(25);
    }

    [Fact]
    public void CleanupSeverity_ShouldShowAScheduledCleanupAsSuccess()
    {
        _displayState.RetrieveCurrentState().Returns(new RestartTaskDisplayState { Username = "SurfUser", IsCleanupActive = true, NextCleanupDate = new DateTime(2026, 12, 1) });

        var sut = Create();

        sut.CleanupSeverity.ShouldBe(NoticeSeverity.Success);
    }

    [Theory]
    [InlineData(false, "Browser_NextDeleteDate_Format ")]
    [InlineData(true, "Browser_CleanupDue ")]
    public void NextCleanup_ShouldShowTheDate_UnlessTheCleanupIsDue(bool isDue, string expectedText)
    {
        _displayState.RetrieveCurrentState().Returns(new RestartTaskDisplayState
        {
            Username = "SurfUser",
            IsCleanupActive = true,
            IsCleanupDue = isDue,
            NextCleanupDate = new DateTime(2026, 12, 1),
        });

        var sut = Create();

        sut.NextDeletionProcessDateMessage.ShouldNotBeNull().ShouldStartWith(expectedText);
    }

    private void RaiseProgress(RestarterCycleProgress progress) =>
        _cycle.ProgressChanged += Raise.Event<EventHandler<RestarterCycleProgress>>(_cycle, progress);
}
