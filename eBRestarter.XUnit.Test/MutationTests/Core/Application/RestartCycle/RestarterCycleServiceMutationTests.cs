using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using NSubstitute;
using Shouldly;
using eBRestarter.Application.Browsers.ObjectArchetypes.DTOs;
using eBRestarter.Application.Browsers.ObjectArchetypes.Enums;
using eBRestarter.Application.Browsers.Ports.Outbound;
using eBRestarter.Application.Cleanup.ObjectArchetypes.DTOs;
using eBRestarter.Application.Cleanup.Ports.Outbound;
using eBRestarter.Application.Cleanup.UseCases;
using eBRestarter.Application.Common.ObjectArchetypes.DTOs;
using eBRestarter.Application.Common.Ports.Outbound;
using eBRestarter.Application.RestartCycle.BehavioralComponents.Services;
using eBRestarter.Application.RestartCycle.ObjectArchetypes.DTOs;
using eBRestarter.Application.RestartCycle.ObjectArchetypes.Enums;
using eBRestarter.Application.Settings.BehavioralComponents.Services;
using eBRestarter.Domain.Services;
using eBRestarter.Domain.ValueObjects;
using eBRestarter.XUnit.Test.Shared.TestDoubles;
using eBRestarter.Application.RestartCycle.BehavioralComponents.Handlers.Interfaces;

namespace eBRestarter.XUnit.Test.MutationTests.Core.Application.RestartCycle;

/// <summary>
/// The phase handlers are substitutes: delays complete at once, the run phase returns the queued results and then
/// waits until the cycle is stopped. Browser, file deletion and validators are substitutes as well.
/// </summary>
[Trait("Category", "Mutation")]
public sealed class RestarterCycleServiceMutationTests
{
    private const string CacheDirectory = @"C:\Profile\Cache";
    private const string CookiesDirectory = @"C:\Profile\Cookies";
    private const int EmergencyCooldownSeconds = 5;
    private const int PauseSeconds = 20;

    private static readonly DateTime Today = new(2027, 1, 15);
    private static readonly TimeSpan WaitTimeout = TimeSpan.FromSeconds(5);

    private readonly IOutboundPortBrowser _browser = Substitute.For<IOutboundPortBrowser>();
    private readonly IOutboundPortBrowserFactory _browserFactory = Substitute.For<IOutboundPortBrowserFactory>();
    private readonly IDelayPhaseHandler _delayPhase = Substitute.For<IDelayPhaseHandler>();
    private readonly IRunBrowserPhaseHandler _runPhase = Substitute.For<IRunBrowserPhaseHandler>();
    private readonly IOutboundPortFileDeletion _fileDeletion = Substitute.For<IOutboundPortFileDeletion>();
    private readonly IOutboundPortApplicationValidator<DeleteBrowserContentRequest> _cleanupValidator =
        Substitute.For<IOutboundPortApplicationValidator<DeleteBrowserContentRequest>>();
    private readonly IOutboundPortApplicationValidator<ManageRestarterCycleRequest> _cycleValidator =
        Substitute.For<IOutboundPortApplicationValidator<ManageRestarterCycleRequest>>();
    private readonly FakeTimeProvider _timeProvider = new(new DateTimeOffset(2027, 1, 15, 12, 0, 0, TimeSpan.Zero));
    private readonly Queue<BrowserPhaseResult> _runResults = new();
    private readonly SemaphoreSlim _waitingInRunPhase = new(0);
    private readonly List<RestarterCycleProgress> _progress = [];
    private readonly SettingsStoreService _settings;
    private readonly RestarterCycleService _sut;

    public RestarterCycleServiceMutationTests()
    {
        (_settings, _) = InMemoryAppConfigRepository.CreateStore(new AppConfig
        {
            Username = "TestUser",
            Browser = new BrowserSettings { Selected = "Firefox", RuntimeHours = 1, RuntimePauseSeconds = PauseSeconds },
        });

        _browser.Start(Arg.Any<string>()).Returns(true);
        _browser.ResolvePaths().Returns(new BrowserPaths([CacheDirectory], [CookiesDirectory], []));
        _browserFactory.Create(Arg.Any<BrowserType>()).Returns(_browser);

        _cleanupValidator.Validate(Arg.Any<DeleteBrowserContentRequest>()).Returns(ValidationResult.Success());
        _cycleValidator.Validate(Arg.Any<ManageRestarterCycleRequest>()).Returns(call =>
        {
            ManageRestarterCycleRequest request = call.Arg<ManageRestarterCycleRequest>();
            if (string.IsNullOrWhiteSpace(request.Username))
            {
                return ValidationResult.Fail("A username is required.");
            }

            return ValidationResult.Success();
        });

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
                if (_runResults.TryDequeue(out BrowserPhaseResult result))
                {
                    return Task.FromResult(result);
                }

                _waitingInRunPhase.Release();
                return WaitForCancellationAsync(call.Arg<CancellationToken>());
            });

        DeleteBrowserContentUseCase deleteUseCase = new(
            _browserFactory,
            _fileDeletion,
            _cleanupValidator,
            NullLogger<DeleteBrowserContentUseCase>.Instance);

        _sut = new RestarterCycleService(
            new BrowserCleanupScheduleService(_timeProvider),
            _browserFactory,
            _settings,
            _delayPhase,
            _runPhase,
            deleteUseCase,
            NullLogger<RestarterCycleService>.Instance,
            _timeProvider,
            _cycleValidator);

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

    private RestarterCycleProgress[] ProgressSnapshot()
    {
        lock (_progress)
        {
            return _progress.ToArray();
        }
    }

    private void ScheduleMissedCleanup(int intervalDays = 7)
    {
        _settings.Update(config => config with
        {
            Browser = config.Browser with { DeleteBrowserCacheIntervalDays = intervalDays, NextBrowserDeleteCacheDate = Today },
        });
    }

    private async Task<Task> StartAndWaitForRunPhaseAsync()
    {
        Task cycle = _sut.StartAsync();
        (await _waitingInRunPhase.WaitAsync(WaitTimeout)).ShouldBeTrue("the cycle did not reach the run phase");
        return cycle;
    }

    private async Task StopAsync(Task cycle)
    {
        await _sut.StopAsync().WaitAsync(WaitTimeout);
        await cycle.WaitAsync(WaitTimeout);
    }

    [Theory]
    [InlineData("firefox", BrowserType.Firefox)]
    [InlineData("CHROME", BrowserType.Chrome)]
    [InlineData("", BrowserType.Edge)]
    [InlineData("Netscape", BrowserType.Edge)]
    public async Task StartAsync_ShouldStartTheSelectedBrowser_RegardlessOfTheCaseOfTheSetting(string selected, BrowserType expected)
    {
        _settings.Update(config => config with { Browser = config.Browser with { Selected = selected } });

        Task cycle = await StartAndWaitForRunPhaseAsync();

        _browserFactory.Received(1).Create(expected);
        _browserFactory.DidNotReceive().Create(Arg.Is<BrowserType>(type => type != expected));

        await StopAsync(cycle);
    }

    [Fact]
    public async Task StartAsync_ShouldReportInvalidSettingsAndReturn_WhenTheUsernameIsMissing()
    {
        _settings.Update(config => config with { Username = " " });

        await _sut.StartAsync().WaitAsync(WaitTimeout);

        _browserFactory.DidNotReceive().Create(Arg.Any<BrowserType>());
        ProgressSnapshot().ShouldHaveSingleItem().ShouldBe(new RestarterCycleProgress(RestartTaskState.Idle, 0, CycleNotice.InvalidSettings));
        _sut.IsRunning.ShouldBeFalse();
    }

    [Fact]
    public async Task Cycle_ShouldEndWithInvalidSettings_WhenTheUsernameIsRemovedWhileItRuns()
    {
        _runResults.Enqueue(BrowserPhaseResult.Completed);
        _delayPhase
            .When(phase => phase.ExecuteAsync(RestartTaskState.Cooldown, Arg.Any<int>(), Arg.Any<Action<RestartTaskState, int>>(), Arg.Any<CancellationToken>()))
            .Do(_ => _settings.Update(config => config with { Username = string.Empty }));

        await _sut.StartAsync().WaitAsync(WaitTimeout);

        _browser.Received(1).Start(Arg.Any<string>());
        ProgressSnapshot()[^1].ShouldBe(new RestarterCycleProgress(RestartTaskState.Idle, 0, CycleNotice.InvalidSettings));
        _sut.IsRunning.ShouldBeFalse();
    }

    [Fact]
    public async Task Cycle_ShouldEndWithFaultedNotice_WhenAnUnexpectedErrorOccurs()
    {
        _browser.Start(Arg.Any<string>()).Returns(_ => throw new InvalidOperationException("The browser could not be launched."));

        await _sut.StartAsync().WaitAsync(WaitTimeout);

        ProgressSnapshot()[^1].ShouldBe(new RestarterCycleProgress(RestartTaskState.Idle, 0, CycleNotice.Faulted));
        _sut.IsRunning.ShouldBeFalse();
    }

    [Fact]
    public async Task Cycle_ShouldRestartTheBrowserRightAfterTheEmergencyCooldown_WhenTheBrowserWasClosedExternally()
    {
        _runResults.Enqueue(BrowserPhaseResult.BrowserClosed);

        Task cycle = await StartAndWaitForRunPhaseAsync();

        _browser.Received(2).Start(Arg.Any<string>());
        await _delayPhase.Received(1).ExecuteAsync(RestartTaskState.Cooldown, EmergencyCooldownSeconds, Arg.Any<Action<RestartTaskState, int>>(), Arg.Any<CancellationToken>());
        await _delayPhase.DidNotReceive().ExecuteAsync(RestartTaskState.Cooldown, PauseSeconds, Arg.Any<Action<RestartTaskState, int>>(), Arg.Any<CancellationToken>());

        await StopAsync(cycle);
    }

    [Fact]
    public async Task Cycle_ShouldNotStartAnotherRound_WhenItWasStoppedDuringAPhaseThatIgnoresTheStop()
    {
        TaskCompletionSource inCooldown = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource releaseCooldown = new(TaskCreationOptions.RunContinuationsAsynchronously);
        _runResults.Enqueue(BrowserPhaseResult.Completed);
        _delayPhase
            .ExecuteAsync(RestartTaskState.Cooldown, Arg.Any<int>(), Arg.Any<Action<RestartTaskState, int>>(), Arg.Any<CancellationToken>())
            .Returns(_ =>
            {
                inCooldown.TrySetResult();
                return releaseCooldown.Task;
            });

        Task cycle = _sut.StartAsync();
        await inCooldown.Task.WaitAsync(WaitTimeout);
        Task stopping = _sut.StopAsync();
        releaseCooldown.SetResult();
        await stopping.WaitAsync(WaitTimeout);
        await cycle.WaitAsync(WaitTimeout);

        _browser.Received(1).Start(Arg.Any<string>());
        ProgressSnapshot()[^1].ShouldBe(new RestarterCycleProgress(RestartTaskState.Idle, 0));
    }

    [Fact]
    public async Task Cycle_ShouldCloseTheRunningBrowser_BeforeTheScheduledCleanup()
    {
        bool browserRunning = true;
        _browser.IsRunning.Returns(_ => browserRunning);
        _browser.When(browser => browser.CloseAsync(Arg.Any<CancellationToken>())).Do(_ => browserRunning = false);
        ScheduleMissedCleanup();

        Task cycle = await StartAndWaitForRunPhaseAsync();

        await _fileDeletion.Received(1).DeleteFilesAsync(
            Arg.Is<IReadOnlyList<string>>(directories => directories.Count == 2 && directories.Contains(CacheDirectory) && directories.Contains(CookiesDirectory)),
            Arg.Any<IProgress<int>>(),
            Arg.Any<CancellationToken>());
        ProgressSnapshot().ShouldNotContain(progress => progress.Notice == CycleNotice.CleanupFailed);

        await StopAsync(cycle);
    }

    [Fact]
    public async Task Cycle_ShouldStartTheBrowserWithoutNotice_WhenTheMissedCleanupSucceeded()
    {
        ScheduleMissedCleanup();

        Task cycle = await StartAndWaitForRunPhaseAsync();

        ProgressSnapshot().ShouldNotContain(progress => progress.Notice == CycleNotice.CleanupFailed);
        await _delayPhase.DidNotReceive().ExecuteAsync(RestartTaskState.Cooldown, Arg.Any<int>(), Arg.Any<Action<RestartTaskState, int>>(), Arg.Any<CancellationToken>());
        _settings.Current.Browser.NextBrowserDeleteCacheDate.ShouldBe(Today.AddDays(7));

        await StopAsync(cycle);
    }

    [Fact]
    public async Task Cycle_ShouldKeepTheCleanupDisabled_WhenItWasSwitchedOffDuringTheCleanup()
    {
        ScheduleMissedCleanup();
        _fileDeletion
            .When(deletion => deletion.DeleteFilesAsync(Arg.Any<IReadOnlyList<string>>(), Arg.Any<IProgress<int>>(), Arg.Any<CancellationToken>()))
            .Do(_ => _settings.Update(config => config with { Browser = config.Browser.WithCleanupInterval(0, _timeProvider) }));

        Task cycle = await StartAndWaitForRunPhaseAsync();

        _settings.Current.Browser.DeleteBrowserCacheIntervalDays.ShouldBe(0);
        _settings.Current.Browser.NextBrowserDeleteCacheDate.ShouldBe(DateTime.MinValue);

        await StopAsync(cycle);
    }

    [Fact]
    public async Task Cycle_ShouldScheduleTheNextCleanupWithTheLatestInterval_WhenTheIntervalChangedDuringTheCleanup()
    {
        ScheduleMissedCleanup(intervalDays: 7);
        _fileDeletion
            .When(deletion => deletion.DeleteFilesAsync(Arg.Any<IReadOnlyList<string>>(), Arg.Any<IProgress<int>>(), Arg.Any<CancellationToken>()))
            .Do(_ => _settings.Update(config => config with { Browser = config.Browser with { DeleteBrowserCacheIntervalDays = 3 } }));

        Task cycle = await StartAndWaitForRunPhaseAsync();

        _settings.Current.Browser.NextBrowserDeleteCacheDate.ShouldBe(Today.AddDays(3));

        await StopAsync(cycle);
    }

    [Fact]
    public async Task Cycle_ShouldShowTheCleaningState_EvenWhenTheCleanupIsRejectedAtOnce()
    {
        _cleanupValidator.Validate(Arg.Any<DeleteBrowserContentRequest>()).Returns(ValidationResult.Fail("Rejected."));
        ScheduleMissedCleanup();

        Task cycle = await StartAndWaitForRunPhaseAsync();

        RestarterCycleProgress[] progress = ProgressSnapshot();
        progress.ShouldContain(new RestarterCycleProgress(RestartTaskState.Cleaning, 0));
        progress.ShouldContain(new RestarterCycleProgress(RestartTaskState.Cooldown, EmergencyCooldownSeconds, CycleNotice.CleanupFailed));
        await _fileDeletion.DidNotReceiveWithAnyArgs().DeleteFilesAsync(default!, default!, default);

        await StopAsync(cycle);
    }

    [Fact]
    public async Task StopAsync_ShouldAllowFurtherStopsAndStarts()
    {
        Task firstCycle = await StartAndWaitForRunPhaseAsync();
        await StopAsync(firstCycle);

        await _sut.StopAsync().WaitAsync(WaitTimeout);
        Task secondCycle = await StartAndWaitForRunPhaseAsync();

        _sut.IsRunning.ShouldBeTrue();

        await StopAsync(secondCycle);
        _sut.IsRunning.ShouldBeFalse();
    }

    [Fact]
    public async Task StopAsync_ShouldReturnOnlyAfterTheCycleHasEnded()
    {
        // The run phase ignores the stop request here, so the cycle can only end after the test releases it.
        TaskCompletionSource inRunPhase = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource<BrowserPhaseResult> releaseRunPhase = new(TaskCreationOptions.RunContinuationsAsynchronously);
        _runPhase
            .ExecuteAsync(Arg.Any<ManageRestarterCycleRequest>(), Arg.Any<IOutboundPortBrowser>(), Arg.Any<Action<RestartTaskState, int>>(), Arg.Any<CancellationToken>())
            .Returns(_ =>
            {
                inRunPhase.TrySetResult();
                return releaseRunPhase.Task;
            });

        Task cycle = _sut.StartAsync();
        await inRunPhase.Task.WaitAsync(WaitTimeout);
        Task stopping = _sut.StopAsync();
        bool stoppedBeforeTheCycleEnded = stopping.IsCompleted;
        releaseRunPhase.SetResult(BrowserPhaseResult.Completed);
        await stopping.WaitAsync(WaitTimeout);
        RestarterCycleProgress finalProgress = ProgressSnapshot()[^1];
        await cycle.WaitAsync(WaitTimeout);

        stoppedBeforeTheCycleEnded.ShouldBeFalse();
        finalProgress.ShouldBe(new RestarterCycleProgress(RestartTaskState.Idle, 0));
        await _browser.Received(1).CloseAsync(Arg.Any<CancellationToken>());
        _browser.Received(1).Start(Arg.Any<string>());
    }

    [Fact]
    public async Task StopAsync_ShouldNoLongerReportRunning_WhenTheFinalIdleStateIsReported()
    {
        List<bool> runningWhenIdleWasReported = new();
        _sut.ProgressChanged += (_, progress) =>
        {
            if (progress.State == RestartTaskState.Idle)
            {
                runningWhenIdleWasReported.Add(_sut.IsRunning);
            }
        };
        Task cycle = await StartAndWaitForRunPhaseAsync();

        await StopAsync(cycle);

        runningWhenIdleWasReported.ShouldHaveSingleItem().ShouldBeFalse();
    }
}
