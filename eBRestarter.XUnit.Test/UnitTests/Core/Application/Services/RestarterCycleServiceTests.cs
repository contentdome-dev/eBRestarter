using Microsoft.Extensions.Time.Testing;
using NSubstitute;
using Shouldly;
using eBRestarter.Core.Application.Browsers.ObjectArchetypes.DTOs;
using eBRestarter.Core.Application.Browsers.ObjectArchetypes.Enums;
using eBRestarter.Core.Application.Browsers.Ports.Outbound;
using eBRestarter.Core.Application.Cleanup.ObjectArchetypes.DTOs;
using eBRestarter.Core.Application.Cleanup.Ports.Outbound;
using eBRestarter.Core.Application.Cleanup.UseCases;
using eBRestarter.Core.Application.Common.ObjectArchetypes.Constants;
using eBRestarter.Core.Application.Common.Ports.Outbound;
using eBRestarter.Core.Application.RestartCycle.BehavioralComponents.Handlers;
using eBRestarter.Core.Application.RestartCycle.BehavioralComponents.Services;
using eBRestarter.Core.Application.RestartCycle.ObjectArchetypes.DTOs;
using eBRestarter.Core.Application.RestartCycle.ObjectArchetypes.Enums;
using eBRestarter.Core.Application.Settings.BehavioralComponents.Services;
using eBRestarter.Core.Application.Settings.ObjectArchetypes.Exceptions;
using eBRestarter.Core.Domain.Services;
using eBRestarter.Core.Domain.ValueObjects;
using eBRestarter.Infrastructure.Cleanup.BehavioralComponents.Validators;
using eBRestarter.Infrastructure.Common.Adapters.Outbound;
using eBRestarter.Infrastructure.RestartCycle.BehavioralComponents.Validators;
using eBRestarter.XUnit.Test.Shared.TestDoubles;

namespace eBRestarter.XUnit.Test.UnitTests.Core.Application.Services;

/// <summary>
/// The phase handlers are substituted: the delay completes immediately, the run phase returns the queued
/// results and afterwards waits until the cycle is stopped. That makes the cycle deterministic without real time.
/// </summary>
[Trait("Category", "Unit")]
public sealed class RestarterCycleServiceTests
{
    private const int TestTimeoutMilliseconds = 10000;

    private readonly IOutboundPortBrowser _browser = Substitute.For<IOutboundPortBrowser>();
    private readonly IOutboundPortBrowserFactory _browserFactory = Substitute.For<IOutboundPortBrowserFactory>();
    private readonly IBrowserCleanupScheduleService _cleanupSchedule = Substitute.For<IBrowserCleanupScheduleService>();
    private readonly IDelayPhaseHandler _delayPhase = Substitute.For<IDelayPhaseHandler>();
    private readonly IRunBrowserPhaseHandler _runPhase = Substitute.For<IRunBrowserPhaseHandler>();
    private readonly IOutboundPortFileDeletion _fileDeletion = Substitute.For<IOutboundPortFileDeletion>();
    private readonly FakeTimeProvider _timeProvider = new(new DateTimeOffset(2026, 11, 28, 12, 0, 0, TimeSpan.Zero));
    private readonly Queue<BrowserPhaseResult> _runResults = new();
    private readonly SemaphoreSlim _waitingInRunPhase = new(0);
    private readonly List<RestarterCycleProgress> _progress = [];
    private readonly SettingsStoreService _settings;
    private readonly InMemoryAppConfigRepository _repository;
    private readonly IOutboundPortApplicationLogger<RestarterCycleService> _logger = Substitute.For<IOutboundPortApplicationLogger<RestarterCycleService>>();
    private readonly RestarterCycleService _sut;

    public RestarterCycleServiceTests()
    {
        (_settings, _repository) = InMemoryAppConfigRepository.CreateStore(new AppConfig
        {
            Username = "TestUser",
            Browser = new BrowserSettings { Selected = "Firefox", RuntimeHours = 1, RuntimePauseSeconds = 20 },
        });

        _browser.Start(Arg.Any<string>()).Returns(true);
        _browser.ResolvePaths().Returns(new BrowserPaths([@"C:\Profile\Cache"], [@"C:\Profile\Cookies"], []));
        _browserFactory.Create(Arg.Any<BrowserType>()).Returns(_browser);

        _delayPhase
            .ExecuteAsync(Arg.Any<RestartTaskState>(), Arg.Any<int>(), Arg.Any<Action<RestartTaskState, int>>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                call.Arg<Action<RestartTaskState, int>>()(call.Arg<RestartTaskState>(), call.Arg<int>());
                return Task.CompletedTask;
            });

        _runPhase
            .ExecuteAsync(Arg.Any<ManageRestarterCycleRequest>(), Arg.Any<IOutboundPortBrowser>(), Arg.Any<Action<RestartTaskState, int>>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                if (_runResults.TryDequeue(out var result))
                {
                    return Task.FromResult(result);
                }

                _waitingInRunPhase.Release();
                return WaitForCancellationAsync(call.Arg<CancellationToken>());
            });

        var deleteUseCase = new DeleteBrowserContentUseCase(
            _browserFactory,
            _fileDeletion,
            new AdapterFluentValidationWrapper<DeleteBrowserContentRequest>(new DeleteBrowserContentValidator()),
            Substitute.For<IOutboundPortApplicationLogger<DeleteBrowserContentUseCase>>());

        _sut = new RestarterCycleService(
            _cleanupSchedule,
            _browserFactory,
            _settings,
            _delayPhase,
            _runPhase,
            deleteUseCase,
            _logger,
            _timeProvider,
            new AdapterFluentValidationWrapper<ManageRestarterCycleRequest>(new ManageRestarterCycleValidator()));

        _sut.ProgressChanged += (_, progress) =>
        {
            lock (_progress)
            {
                _progress.Add(progress);
            }
        };
    }

    private static async Task<BrowserPhaseResult> WaitForCancellationAsync(CancellationToken token)
    {
        await Task.Delay(Timeout.Infinite, token);
        return BrowserPhaseResult.Completed;
    }

    private async Task WaitForRunPhaseAsync()
    {
        (await _waitingInRunPhase.WaitAsync(TimeSpan.FromSeconds(5))).ShouldBeTrue("the cycle did not reach the run phase");

        // The substituted phases complete at once, so the run reaches the run phase before StartAsync has stored it as
        // the running cycle. In the app the initial delay of 5 seconds lies in between.
        SpinWait.SpinUntil(() => _sut.IsRunning, TimeSpan.FromSeconds(5)).ShouldBeTrue("the cycle was not stored as running");
    }

    /// <summary>
    /// Uses the real date rules. The current time in the tests is 2026-11-28 at 12:00.
    /// </summary>
    private void ScheduleCleanupWithRealRules(DateTime nextCleanup, int intervalDays = 1)
    {
        var schedule = new BrowserCleanupScheduleService(_timeProvider);
        _cleanupSchedule.ShouldRunCleanupNow(Arg.Any<int>(), Arg.Any<DateTime>())
            .Returns(call => schedule.ShouldRunCleanupNow(call.ArgAt<int>(0), call.ArgAt<DateTime>(1)));
        _cleanupSchedule.CalculateNextCleanupDateAfterRun(Arg.Any<DateTime>(), Arg.Any<int>())
            .Returns(call => schedule.CalculateNextCleanupDateAfterRun(call.ArgAt<DateTime>(0), call.ArgAt<int>(1)));

        _settings.Update(config => config with
        {
            Browser = config.Browser with { DeleteBrowserCacheIntervalDays = intervalDays, NextBrowserDeleteCacheDate = nextCleanup },
        });
    }

    private async Task<Task> StartAndWaitForRunPhaseAsync()
    {
        var cycle = _sut.StartAsync();
        await WaitForRunPhaseAsync();
        return cycle;
    }

    [Fact(Timeout = TestTimeoutMilliseconds)]
    public async Task StartAsync_ShouldOpenTheSurfbarOfTheConfiguredUserInTheConfiguredBrowser()
    {
        var cycle = await StartAndWaitForRunPhaseAsync();

        _browserFactory.Received().Create(BrowserType.Firefox);
        _browser.Received(1).Start("https://www.ebesucher.de/surfbar/TestUser");
        _sut.IsRunning.ShouldBeTrue();

        await _sut.StopAsync();
        await cycle;
    }

    [Fact(Timeout = TestTimeoutMilliseconds)]
    public async Task StopAsync_ShouldCloseTheBrowserAndReportIdleLast()
    {
        var cycle = await StartAndWaitForRunPhaseAsync();

        await _sut.StopAsync();
        await cycle;

        await _browser.Received(1).CloseAsync(Arg.Any<CancellationToken>());
        _progress[^1].ShouldBe(new RestarterCycleProgress(RestartTaskState.Idle, 0));
        _sut.IsRunning.ShouldBeFalse();
    }

    [Fact(Timeout = TestTimeoutMilliseconds)]
    public async Task Cycle_ShouldCloseTheBrowserAndCoolDown_AfterTheRuntime()
    {
        _runResults.Enqueue(BrowserPhaseResult.Completed);

        var cycle = await StartAndWaitForRunPhaseAsync();

        await _browser.Received(1).CloseAsync(Arg.Any<CancellationToken>());
        await _delayPhase.Received(1).ExecuteAsync(RestartTaskState.Cooldown, 20, Arg.Any<Action<RestartTaskState, int>>(), Arg.Any<CancellationToken>());
        _browser.Received(2).Start(Arg.Any<string>());

        await _sut.StopAsync();
        await cycle;
    }

    [Fact(Timeout = TestTimeoutMilliseconds)]
    public async Task Cycle_ShouldReportBrowserClosedNotice_WhenTheBrowserWasClosedExternally()
    {
        _runResults.Enqueue(BrowserPhaseResult.BrowserClosed);

        var cycle = await StartAndWaitForRunPhaseAsync();

        _progress.ShouldContain(progress => progress.State == RestartTaskState.Cooldown && progress.Notice == CycleNotice.BrowserClosedUnexpectedly);

        await _sut.StopAsync();
        await cycle;
    }

    [Fact(Timeout = TestTimeoutMilliseconds)]
    public async Task Cycle_ShouldRetryWithNotice_WhenTheBrowserCannotBeStarted()
    {
        _browser.Start(Arg.Any<string>()).Returns(false, true);

        var cycle = await StartAndWaitForRunPhaseAsync();

        _progress.ShouldContain(progress => progress.Notice == CycleNotice.BrowserStartFailed);
        _browser.Received(2).Start(Arg.Any<string>());

        await _sut.StopAsync();
        await cycle;
    }

    [Fact(Timeout = TestTimeoutMilliseconds)]
    public async Task StartAsync_ShouldNotStart_WhenNoUsernameIsConfigured()
    {
        _settings.Update(config => config with { Username = string.Empty });

        await _sut.StartAsync();

        _browserFactory.DidNotReceive().Create(Arg.Any<BrowserType>());
        _progress.ShouldHaveSingleItem().ShouldBe(new RestarterCycleProgress(RestartTaskState.Idle, 0, CycleNotice.InvalidSettings));
    }

    [Fact(Timeout = TestTimeoutMilliseconds)]
    public async Task Cycle_ShouldUseChangedSettings_FromTheNextRoundOn()
    {
        _runResults.Enqueue(BrowserPhaseResult.Completed);
        _delayPhase
            .When(phase => phase.ExecuteAsync(RestartTaskState.Cooldown, Arg.Any<int>(), Arg.Any<Action<RestartTaskState, int>>(), Arg.Any<CancellationToken>()))
            .Do(_ => _settings.Update(config => config with { Username = "NewUser" }));

        var cycle = await StartAndWaitForRunPhaseAsync();

        _browser.Received(1).Start("https://www.ebesucher.de/surfbar/TestUser");
        _browser.Received(1).Start("https://www.ebesucher.de/surfbar/NewUser");

        await _sut.StopAsync();
        await cycle;
    }

    [Fact(Timeout = TestTimeoutMilliseconds)]
    public async Task Cycle_ShouldCleanTheProfileAndScheduleTheNextCleanup_WhenACleanupBecomesDueWhileTheBrowserRuns()
    {
        var midnight = new DateTimeOffset(2026, 11, 29, 0, 0, 0, TimeSpan.Zero);
        ScheduleCleanupWithRealRules(midnight.DateTime, intervalDays: 7);
        _browser.When(browser => browser.Start(Arg.Any<string>())).Do(_ => _timeProvider.SetUtcNow(midnight));
        _runResults.Enqueue(BrowserPhaseResult.CleanupDue);

        var cycle = await StartAndWaitForRunPhaseAsync();

        await _fileDeletion.Received(1).DeleteFilesAsync(
            Arg.Is<IReadOnlyList<string>>(dirs => dirs.Contains(@"C:\Profile\Cache") && dirs.Contains(@"C:\Profile\Cookies")),
            Arg.Any<IProgress<int>>(),
            Arg.Any<CancellationToken>());
        _settings.Current.Browser.NextBrowserDeleteCacheDate.ShouldBe(new DateTime(2026, 12, 6));
        _progress.ShouldContain(progress => progress.State == RestartTaskState.Cleaning);
        Received.InOrder(() =>
        {
            _browser.Start(Arg.Any<string>());
            _fileDeletion.DeleteFilesAsync(Arg.Any<IReadOnlyList<string>>(), Arg.Any<IProgress<int>>(), Arg.Any<CancellationToken>());
            _browser.Start(Arg.Any<string>());
        });

        await _sut.StopAsync();
        await cycle;
    }

    [Theory(Timeout = TestTimeoutMilliseconds)]
    [InlineData(28)]
    [InlineData(20)]
    public async Task Cycle_ShouldMakeUpForAMissedCleanup_BeforeItStartsTheBrowser(int dueDayInNovember)
    {
        ScheduleCleanupWithRealRules(new DateTime(2026, 11, dueDayInNovember));

        var cycle = await StartAndWaitForRunPhaseAsync();

        Received.InOrder(() =>
        {
            _fileDeletion.DeleteFilesAsync(Arg.Any<IReadOnlyList<string>>(), Arg.Any<IProgress<int>>(), Arg.Any<CancellationToken>());
            _browser.Start(Arg.Any<string>());
        });
        _settings.Current.Browser.NextBrowserDeleteCacheDate.ShouldBe(new DateTime(2026, 11, 29));

        await _sut.StopAsync();
        await cycle;
    }

    [Fact(Timeout = TestTimeoutMilliseconds)]
    public async Task Cycle_ShouldNotClean_WhenTheCleanupIsNotDueYet()
    {
        var tomorrow = new DateTime(2026, 11, 29);
        ScheduleCleanupWithRealRules(tomorrow);

        var cycle = await StartAndWaitForRunPhaseAsync();

        await _fileDeletion.DidNotReceiveWithAnyArgs().DeleteFilesAsync(default!, default!, default);
        _settings.Current.Browser.NextBrowserDeleteCacheDate.ShouldBe(tomorrow);

        await _sut.StopAsync();
        await cycle;
    }

    [Fact(Timeout = TestTimeoutMilliseconds)]
    public async Task Cycle_ShouldShowANoticeAndStartTheBrowser_WhenAMissedCleanupFails()
    {
        ScheduleCleanupWithRealRules(new DateTime(2026, 11, 28));
        _browser.IsRunning.Returns(true);

        var cycle = await StartAndWaitForRunPhaseAsync();

        await _fileDeletion.DidNotReceiveWithAnyArgs().DeleteFilesAsync(default!, default!, default);
        _progress.ShouldContain(progress => progress.State == RestartTaskState.Cooldown && progress.Notice == CycleNotice.CleanupFailed);
        _browser.Received(1).Start(Arg.Any<string>());

        await _sut.StopAsync();
        await cycle;
    }

    [Fact(Timeout = TestTimeoutMilliseconds)]
    public async Task StartAsync_ShouldStopTheRunningCycleBeforeStartingANewOne()
    {
        var firstCycle = await StartAndWaitForRunPhaseAsync();

        var secondCycle = _sut.StartAsync();
        await firstCycle.WaitAsync(TimeSpan.FromSeconds(5));
        await WaitForRunPhaseAsync();

        await _browser.Received(1).CloseAsync(Arg.Any<CancellationToken>());
        _sut.IsRunning.ShouldBeTrue();

        await _sut.StopAsync();
        await secondCycle;
    }

    [Fact(Timeout = TestTimeoutMilliseconds)]
    public async Task StartAsync_ShouldNotReportTheReplacedRunAsStopped()
    {
        var firstCycle = await StartAndWaitForRunPhaseAsync();

        var secondCycle = _sut.StartAsync();
        await firstCycle.WaitAsync(TimeSpan.FromSeconds(5));
        await WaitForRunPhaseAsync();

        lock (_progress)
        {
            _progress.ShouldNotContain(progress => progress.State == RestartTaskState.Idle);
        }

        await _sut.StopAsync();
        await secondCycle;
        _progress[^1].State.ShouldBe(RestartTaskState.Idle);
    }

    [Fact(Timeout = TestTimeoutMilliseconds)]
    public async Task StartAsync_ShouldNotReportTheStoppedRunAsStopped_WhenAStartFollowsWhileTheBrowserCloses()
    {
        var closing = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var closeStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _browser.CloseAsync(Arg.Any<CancellationToken>()).Returns(_ =>
        {
            closeStarted.TrySetResult();
            return closing.Task;
        });
        var firstCycle = await StartAndWaitForRunPhaseAsync();

        var stopping = _sut.StopAsync();
        await closeStarted.Task.WaitAsync(TimeSpan.FromSeconds(5));
        var secondCycle = _sut.StartAsync();
        _browser.CloseAsync(Arg.Any<CancellationToken>()).Returns(Task.CompletedTask);
        closing.SetResult();
        await stopping;
        await firstCycle;
        await WaitForRunPhaseAsync();

        lock (_progress)
        {
            _progress.ShouldNotContain(progress => progress.State == RestartTaskState.Idle);
        }

        _sut.IsRunning.ShouldBeTrue();
        await _sut.StopAsync();
        await secondCycle;
    }

    [Fact(Timeout = TestTimeoutMilliseconds)]
    public async Task Cycle_ShouldKeepTheNextCleanupDate_WhenItCannotBeSaved()
    {
        ScheduleCleanupWithRealRules(new DateTime(2026, 11, 28));
        _repository.FailSaves = true;
        _runResults.Enqueue(BrowserPhaseResult.Completed);

        var cycle = await StartAndWaitForRunPhaseAsync();

        await _fileDeletion.Received(1).DeleteFilesAsync(Arg.Any<IReadOnlyList<string>>(), Arg.Any<IProgress<int>>(), Arg.Any<CancellationToken>());
        _settings.Current.Browser.NextBrowserDeleteCacheDate.ShouldBe(new DateTime(2026, 11, 29));
        _logger.Received(1).LogWarning(LogEventIds.Configuration.ConfigurationSaveFailed, Arg.Any<SettingsNotSavedException>(), Arg.Any<string>());
        _sut.IsRunning.ShouldBeTrue();

        await _sut.StopAsync();
        await cycle;
    }
}
