using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Shouldly;
using eBRestarter.Application.Browsers.ObjectArchetypes.Enums;
using eBRestarter.Application.Browsers.ObjectArchetypes.Models;
using eBRestarter.Application.Browsers.Ports.Inbound;
using eBRestarter.Application.RestartCycle.ObjectArchetypes.DTOs;
using eBRestarter.Application.RestartCycle.ObjectArchetypes.Enums;
using eBRestarter.Application.RestartCycle.Ports.Inbound;
using eBRestarter.Application.Settings.Ports.Inbound;
using eBRestarter.Domain.ValueObjects;
using eBRestarter.Presentation.BehavioralComponents.Providers.Interfaces;
using eBRestarter.Presentation.BehavioralComponents.Services.Interfaces;
using eBRestarter.Presentation.ObjectArchetypes.Enums;
using eBRestarter.Presentation.UIStateComponents.ViewModels.Components;
using eBRestarter.XUnit.Test.Shared.TestDoubles;

namespace eBRestarter.XUnit.Test.MutationTests.Presentation.ViewModels.Components;

[Trait("Category", "Mutation")]
public sealed class ViewModelRestartTaskMutationTests
{
    private readonly IInboundPortBrowserCatalog _browserCatalog = Substitute.For<IInboundPortBrowserCatalog>();
    private readonly IInboundPortRestarterCycleService _cycle = Substitute.For<IInboundPortRestarterCycleService>();
    private readonly IDialogService _dialogService = Substitute.For<IDialogService>();
    private readonly ImmediateUiDispatcher _dispatcher = new();
    private readonly IInboundPortRestartTaskDisplayStateHandler _displayState = Substitute.For<IInboundPortRestartTaskDisplayStateHandler>();
    private readonly ILocalizationProvider _localization = Substitute.For<ILocalizationProvider>();

    private IInboundPortSettingsStore _store = null!;

    public ViewModelRestartTaskMutationTests()
    {
        _localization.RetrieveString(Arg.Any<string>()).Returns(call => call.Arg<string>());
        SetInstalledBrowsers(true);
        _displayState.RetrieveCurrentState().Returns(new RestartTaskDisplayState { Username = "SurfUser", SelectedBrowser = "Edge" });
    }

    private ImmediateUiDispatcher.ManualTimer Timer => _dispatcher.Timers.ShouldHaveSingleItem();

    private void SetInstalledBrowsers(params bool[] installed)
    {
        _browserCatalog.FindBrowsersAsync().Returns(Task.FromResult<IReadOnlyList<BrowserInfo>>(
            installed.Select((isInstalled, index) => new BrowserInfo { Type = (BrowserType)index, IsInstalled = isInstalled }).ToList()));
    }

    private ViewModelRestartTask Create(AppConfig? config = null)
    {
        (_store, _) = InMemoryAppConfigRepository.CreateStore(config ?? new AppConfig { Username = "SurfUser" });

        return new ViewModelRestartTask(
            _browserCatalog,
            _dialogService,
            _localization,
            NullLogger<ViewModelRestartTask>.Instance,
            _cycle,
            _displayState,
            _store,
            _dispatcher);
    }

    private void RaiseProgress(RestarterCycleProgress progress)
    {
        _cycle.ProgressChanged += Raise.Event<EventHandler<RestarterCycleProgress>>(_cycle, progress);
    }

    [Fact]
    public void Constructor_ShouldMarkTheCycleAsActive_WhenItStartsWithTheProgram()
    {
        ViewModelRestartTask sut = Create(new AppConfig { Username = "SurfUser", Browser = new BrowserSettings { StartBrowserWithProgrammStart = true } });

        sut.IsActive.ShouldBeTrue();
        sut.StatusSeverity.ShouldBe(NoticeSeverity.Success);
        sut.StatusLabel.ShouldBe("Task_StateActive");
    }

    [Fact]
    public void Constructor_ShouldStartTheBrowserCheckTimer()
    {
        Create();

        Timer.IsRunning.ShouldBeTrue();
        Timer.Interval.ShouldBe(TimeSpan.FromSeconds(5));
    }

    [Fact]
    public void Constructor_ShouldAssumeInstalledBrowsers_UntilTheCheckAnswers()
    {
        _browserCatalog.FindBrowsersAsync().Returns(new TaskCompletionSource<IReadOnlyList<BrowserInfo>>().Task);

        ViewModelRestartTask sut = Create();

        sut.HasInstalledBrowsers.ShouldBeTrue();
    }

    [Fact]
    public void Constructor_ShouldReportMissingBrowsers()
    {
        SetInstalledBrowsers(false, false);

        ViewModelRestartTask sut = Create();

        sut.HasInstalledBrowsers.ShouldBeFalse();
    }

    [Fact]
    public void Constructor_ShouldCountOneInstalledBrowserAsEnough()
    {
        SetInstalledBrowsers(false, true, false);

        ViewModelRestartTask sut = Create();

        sut.HasInstalledBrowsers.ShouldBeTrue();
    }

    [Fact]
    public void Constructor_ShouldShowPlaceholders_WhenNoUserOrBrowserIsConfigured()
    {
        _displayState.RetrieveCurrentState().Returns(new RestartTaskDisplayState());

        ViewModelRestartTask sut = Create();

        sut.Username.ShouldBe("-");
        sut.ChosenBrowser.ShouldBe("Task_DefaultBrowser");
    }

    [Fact]
    public void Constructor_ShouldShowTheCleanupAsDisabled_WhenItIsOff()
    {
        ViewModelRestartTask sut = Create();

        sut.DeleteBrowserContentIsActive.ShouldBeFalse();
        sut.CleanupSeverity.ShouldBe(NoticeSeverity.Informational);
        sut.DeleteIsActivatedMessage.ShouldBe("Disabled");
        sut.NextDeletionProcessMessage.ShouldBeEmpty();
        sut.NextDeletionProcessDateMessage.ShouldBeEmpty();
    }

    [Fact]
    public void Constructor_ShouldShowTheCleanupAsActivated_WhenItIsScheduled()
    {
        _displayState.RetrieveCurrentState().Returns(new RestartTaskDisplayState
        {
            Username = "SurfUser",
            IsCleanupActive = true,
            IsCleanupDue = true,
            NextCleanupDate = new DateTime(2026, 12, 1),
        });

        ViewModelRestartTask sut = Create();

        sut.DeleteIsActivatedMessage.ShouldBe("Activate");
        sut.NextDeletionProcessMessage.ShouldBe("NextDeletionProcess");
    }

    [Fact]
    public void SettingsChange_ShouldRefreshTheDisplayedSettings()
    {
        ViewModelRestartTask sut = Create();
        _displayState.RetrieveCurrentState().Returns(new RestartTaskDisplayState { Username = "NewUser", SelectedBrowser = "Firefox" });

        _store.Update(config => config with { Username = "NewUser" });

        sut.Username.ShouldBe("NewUser");
        sut.ChosenBrowser.ShouldBe("Firefox");
    }

    [Fact]
    public void SettingsChange_ShouldBeIgnored_AfterDispose()
    {
        ViewModelRestartTask sut = Create();
        _displayState.RetrieveCurrentState().Returns(new RestartTaskDisplayState { Username = "NewUser" });
        sut.Dispose();

        _store.Update(config => config with { Username = "NewUser" });

        sut.Username.ShouldBe("SurfUser");
    }

    [Theory]
    [InlineData(true, true)]
    [InlineData(false, false)]
    [InlineData(null, false)]
    public async Task StartCommand_ShouldStartOrStopTheCycle(bool? isChecked, bool expectedIsActive)
    {
        ViewModelRestartTask sut = Create();
        sut.IsActive = !expectedIsActive;

        await sut.ExecuteStartTimerSchedulerCommand.ExecuteAsync(isChecked);

        sut.IsActive.ShouldBe(expectedIsActive);
        await _cycle.Received(expectedIsActive ? 1 : 0).StartAsync();
        await _cycle.Received(expectedIsActive ? 0 : 1).StopAsync();
        await _dialogService.DidNotReceiveWithAnyArgs().ShowMessageAsync(default!, default!, default);
    }

    [Fact]
    public void Dispose_ShouldStopTheTimerAndIgnoreLaterProgress()
    {
        ViewModelRestartTask sut = Create();
        sut.Dispose();

        RaiseProgress(new RestarterCycleProgress(RestartTaskState.Cooldown, 42));

        Timer.IsRunning.ShouldBeFalse();
        sut.SecondsRemaining.ShouldBe(0);
    }

    [Fact]
    public void Dispose_ShouldStopTheBrowserCheck()
    {
        ViewModelRestartTask sut = Create();
        sut.Dispose();
        _browserCatalog.ClearReceivedCalls();

        Timer.Fire();

        _browserCatalog.DidNotReceive().FindBrowsersAsync();
    }

    [Theory]
    [InlineData(2, 4, 50)]
    [InlineData(3, 4, 75)]
    [InlineData(0, 0, 0)]
    public void CleaningProgress_ShouldBeTheShareOfCompletedSteps(int completed, int total, double expectedProgress)
    {
        ViewModelRestartTask sut = Create();

        RaiseProgress(new RestarterCycleProgress(RestartTaskState.Cleaning, 0, CycleNotice.None, completed, total));

        sut.PhaseProgress.ShouldBe(expectedProgress);
        sut.StatusInfoText.ShouldBe("Task_StatusCleaning");
    }

    [Fact]
    public void CountdownProgress_ShouldStayAtZero_ForAPhaseWithoutDuration()
    {
        ViewModelRestartTask sut = Create();

        RaiseProgress(new RestarterCycleProgress(RestartTaskState.Running, 0));

        sut.PhaseProgress.ShouldBe(0);
        sut.StatusInfoText.ShouldBe("Task_StatusRunning");
    }

    [Fact]
    public void CountdownProgress_ShouldRestart_WhenTheNoticeChanges()
    {
        ViewModelRestartTask sut = Create();
        RaiseProgress(new RestarterCycleProgress(RestartTaskState.Cooldown, 100));
        RaiseProgress(new RestarterCycleProgress(RestartTaskState.Cooldown, 60));

        RaiseProgress(new RestarterCycleProgress(RestartTaskState.Cooldown, 40, CycleNotice.BrowserClosedUnexpectedly));
        RaiseProgress(new RestarterCycleProgress(RestartTaskState.Cooldown, 30, CycleNotice.BrowserClosedUnexpectedly));

        sut.PhaseProgress.ShouldBe(25);
    }

    [Fact]
    public void CountdownProgress_ShouldRestart_WhenTheRemainingTimeGrows()
    {
        ViewModelRestartTask sut = Create();
        RaiseProgress(new RestarterCycleProgress(RestartTaskState.Cooldown, 50));

        RaiseProgress(new RestarterCycleProgress(RestartTaskState.Cooldown, 80));
        RaiseProgress(new RestarterCycleProgress(RestartTaskState.Cooldown, 60));

        sut.PhaseProgress.ShouldBe(25);
    }

    [Theory]
    [InlineData(RestartTaskState.InitialDelay, CycleNotice.None, "Task_StatusStartIn")]
    [InlineData(RestartTaskState.Cooldown, CycleNotice.None, "Task_StatusRestartIn")]
    [InlineData(RestartTaskState.Idle, CycleNotice.None, "Task_StatusStopped")]
    [InlineData(RestartTaskState.Running, CycleNotice.InvalidSettings, "Task_NoticeInvalidSettings")]
    [InlineData(RestartTaskState.Running, CycleNotice.BrowserClosedUnexpectedly, "Task_NoticeBrowserClosed")]
    [InlineData(RestartTaskState.Running, CycleNotice.CleanupFailed, "Task_NoticeCleanupFailed")]
    [InlineData(RestartTaskState.Running, CycleNotice.Faulted, "Task_NoticeFaulted")]
    public void Progress_ShouldDescribeStateAndNotice(RestartTaskState state, CycleNotice notice, string expectedText)
    {
        ViewModelRestartTask sut = Create();

        RaiseProgress(new RestarterCycleProgress(state, 30, notice));

        sut.StatusInfoText.ShouldBe(expectedText);
    }

    [Fact]
    public void Progress_ShouldKeepTheToggle_WhileTheCycleIsNotIdle()
    {
        ViewModelRestartTask sut = Create();
        sut.IsActive = true;

        RaiseProgress(new RestarterCycleProgress(RestartTaskState.Running, 30));

        sut.IsActive.ShouldBeTrue();
    }

    [Fact]
    public void BrowserCheck_ShouldStopAnActiveCycle_WhenNoBrowserIsInstalledAnyMore()
    {
        ViewModelRestartTask sut = Create(new AppConfig { Username = "SurfUser", Browser = new BrowserSettings { StartBrowserWithProgrammStart = true } });
        SetInstalledBrowsers(false);

        Timer.Fire();

        sut.HasInstalledBrowsers.ShouldBeFalse();
        sut.IsActive.ShouldBeFalse();
        _cycle.Received(1).StopAsync();
    }

    [Fact]
    public void BrowserCheck_ShouldNotStopAnInactiveCycle()
    {
        ViewModelRestartTask sut = Create();
        SetInstalledBrowsers(false);

        Timer.Fire();

        sut.HasInstalledBrowsers.ShouldBeFalse();
        _cycle.DidNotReceive().StopAsync();
    }

    [Fact]
    public void BrowserCheck_ShouldNotStopTheCycle_WhileBrowsersAreInstalled()
    {
        ViewModelRestartTask sut = Create(new AppConfig { Username = "SurfUser", Browser = new BrowserSettings { StartBrowserWithProgrammStart = true } });

        Timer.Fire();

        sut.IsActive.ShouldBeTrue();
        _cycle.DidNotReceive().StopAsync();
    }

    [Fact]
    public void BrowserCheck_ShouldRunOnEveryTick()
    {
        ViewModelRestartTask sut = Create();
        SetInstalledBrowsers(false);
        Timer.Fire();
        SetInstalledBrowsers(true);

        Timer.Fire();

        sut.HasInstalledBrowsers.ShouldBeTrue();
        _browserCatalog.Received(3).FindBrowsersAsync();
    }

    [Fact]
    public void BrowserCheck_ShouldSkipATick_WhileThePreviousCheckRuns()
    {
        ViewModelRestartTask sut = Create();
        TaskCompletionSource<IReadOnlyList<BrowserInfo>> pendingCheck = new();
        _browserCatalog.FindBrowsersAsync().Returns(pendingCheck.Task);
        Timer.Fire();

        Timer.Fire();

        _browserCatalog.Received(2).FindBrowsersAsync();
        pendingCheck.SetResult(new List<BrowserInfo>());
        sut.HasInstalledBrowsers.ShouldBeFalse();

        Timer.Fire();

        _browserCatalog.Received(3).FindBrowsersAsync();
    }
}
