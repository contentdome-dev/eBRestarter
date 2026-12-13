using Microsoft.Extensions.Time.Testing;
using NSubstitute;
using Shouldly;
using eBRestarter.Application.Browsers.ObjectArchetypes.Enums;
using eBRestarter.Application.Browsers.Ports.Outbound;
using eBRestarter.Application.RestartCycle.BehavioralComponents.Handlers;
using eBRestarter.Application.RestartCycle.ObjectArchetypes.DTOs;
using eBRestarter.Application.RestartCycle.ObjectArchetypes.Enums;
using eBRestarter.Application.Settings.BehavioralComponents.Services;
using eBRestarter.Domain.ValueObjects;
using eBRestarter.XUnit.Test.Shared.TestDoubles;

namespace eBRestarter.XUnit.Test.MutationTests.Core.Application.RestartCycle;

/// <summary>
/// The fake clock moves on by one second only after the handler has reported the current second, so no tick
/// gets lost while the handler is still busy. The browser is a substitute.
/// </summary>
[Trait("Category", "Mutation")]
public sealed class RunBrowserPhaseHandlerMutationTests
{
    private const int RuntimeSeconds = 12;

    private static readonly DateTime Now = new(2027, 1, 15, 12, 0, 0);
    private static readonly TimeSpan OneSecond = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan WaitTimeout = TimeSpan.FromSeconds(5);

    private readonly FakeTimeProvider _timeProvider = new(new DateTimeOffset(Now, TimeSpan.Zero));
    private readonly IOutboundPortBrowser _browser = Substitute.For<IOutboundPortBrowser>();
    private readonly List<int> _reportedSeconds = [];
    private readonly SemaphoreSlim _reported = new(0);
    private readonly SettingsStoreService _settings;
    private readonly RunBrowserPhaseHandler _sut;

    public RunBrowserPhaseHandlerMutationTests()
    {
        (_settings, _) = InMemoryAppConfigRepository.CreateStore();
        _sut = new RunBrowserPhaseHandler(_settings, _timeProvider);
    }

    private static ManageRestarterCycleRequest Request(bool checkBrowserAlive, int runtimeSeconds = RuntimeSeconds) =>
        new(BrowserType.Firefox, "TestUser", runtimeSeconds, PauseSeconds: 20, checkBrowserAlive);

    private void Report(RestartTaskState state, int secondsRemaining)
    {
        state.ShouldBe(RestartTaskState.Running);

        lock (_reportedSeconds)
        {
            _reportedSeconds.Add(secondsRemaining);
        }

        _reported.Release();
    }

    private void ScheduleCleanup(int intervalDays, DateTime nextCleanup)
    {
        _settings.Update(config => config with
        {
            Browser = config.Browser with { DeleteBrowserCacheIntervalDays = intervalDays, NextBrowserDeleteCacheDate = nextCleanup },
        });
    }

    private async Task<BrowserPhaseResult> RunAsync(ManageRestarterCycleRequest request, int seconds)
    {
        Task<BrowserPhaseResult> phase = _sut.ExecuteAsync(request, _browser, Report, CancellationToken.None);

        for (int second = 0; second < seconds; second++)
        {
            Task<bool> reported = _reported.WaitAsync(WaitTimeout);
            await Task.WhenAny(reported, phase);
            phase.IsCompleted.ShouldBeFalse($"the phase ended after {second} of {seconds} seconds");
            (await reported).ShouldBeTrue("the phase did not report the remaining seconds");
            _timeProvider.Advance(OneSecond);
        }

        return await phase.WaitAsync(WaitTimeout);
    }

    private static int[] CountdownFrom(int seconds, int lastReportedSecond = 0) =>
        Enumerable.Range(lastReportedSecond, seconds - lastReportedSecond + 1).Reverse().ToArray();

    [Fact]
    public async Task ExecuteAsync_ShouldCountDownTheRuntimeAndComplete_WhenTheBrowserKeepsRunning()
    {
        _browser.IsRunning.Returns(true);

        BrowserPhaseResult result = await RunAsync(Request(checkBrowserAlive: true), RuntimeSeconds);

        result.ShouldBe(BrowserPhaseResult.Completed);
        _reportedSeconds.ShouldBe(CountdownFrom(RuntimeSeconds));
    }

    [Fact]
    public async Task ExecuteAsync_ShouldDetectAClosedBrowser_AtTheFirstCheckAfterTheStartupGracePeriod()
    {
        _browser.IsRunning.Returns(false);

        BrowserPhaseResult result = await RunAsync(Request(checkBrowserAlive: true), 7);

        result.ShouldBe(BrowserPhaseResult.BrowserClosed);
        _reportedSeconds.ShouldBe(CountdownFrom(RuntimeSeconds, lastReportedSecond: 6));
    }

    [Fact]
    public async Task ExecuteAsync_ShouldIgnoreAClosedBrowser_WhenTheCheckIsDisabled()
    {
        _browser.IsRunning.Returns(false);

        BrowserPhaseResult result = await RunAsync(Request(checkBrowserAlive: false), RuntimeSeconds);

        result.ShouldBe(BrowserPhaseResult.Completed);
        _reportedSeconds.ShouldBe(CountdownFrom(RuntimeSeconds));
    }

    [Fact]
    public async Task ExecuteAsync_ShouldEndAtOnce_WhenACleanupIsAlreadyDue()
    {
        _browser.IsRunning.Returns(true);
        ScheduleCleanup(intervalDays: 1, Now.AddDays(-1));

        BrowserPhaseResult result = await RunAsync(Request(checkBrowserAlive: true), 0);

        result.ShouldBe(BrowserPhaseResult.CleanupDue);
        _reportedSeconds.ShouldBeEmpty();
    }

    [Fact]
    public async Task ExecuteAsync_ShouldEnd_WhenTheCleanupBecomesDueWhileTheBrowserRuns()
    {
        _browser.IsRunning.Returns(true);
        ScheduleCleanup(intervalDays: 1, Now.AddSeconds(2));

        BrowserPhaseResult result = await RunAsync(Request(checkBrowserAlive: true), 2);

        result.ShouldBe(BrowserPhaseResult.CleanupDue);
        _reportedSeconds.ShouldBe([RuntimeSeconds, RuntimeSeconds - 1]);
    }

    [Fact]
    public async Task ExecuteAsync_ShouldIgnoreTheCleanupDate_WhenTheCleanupIsDisabled()
    {
        _browser.IsRunning.Returns(true);
        ScheduleCleanup(intervalDays: 0, Now.AddDays(-1));

        BrowserPhaseResult result = await RunAsync(Request(checkBrowserAlive: false, runtimeSeconds: 2), 2);

        result.ShouldBe(BrowserPhaseResult.Completed);
        _reportedSeconds.ShouldBe([2, 1, 0]);
    }

    [Fact]
    public async Task ExecuteAsync_ShouldThrowWithoutReporting_WhenAlreadyCancelled()
    {
        using CancellationTokenSource cancellation = new();
        await cancellation.CancelAsync();

        await Should.ThrowAsync<OperationCanceledException>(() => _sut.ExecuteAsync(Request(checkBrowserAlive: false), _browser, Report, cancellation.Token));

        _reportedSeconds.ShouldBeEmpty();
    }

    [Fact]
    public async Task ExecuteAsync_ShouldThrow_WhenAnArgumentIsMissing()
    {
        await Should.ThrowAsync<ArgumentNullException>(() => _sut.ExecuteAsync(null!, _browser, Report, CancellationToken.None).WaitAsync(WaitTimeout));
        await Should.ThrowAsync<ArgumentNullException>(() => _sut.ExecuteAsync(Request(checkBrowserAlive: false), null!, Report, CancellationToken.None).WaitAsync(WaitTimeout));
        await Should.ThrowAsync<ArgumentNullException>(() => _sut.ExecuteAsync(Request(checkBrowserAlive: false), _browser, null!, CancellationToken.None).WaitAsync(WaitTimeout));
    }
}
