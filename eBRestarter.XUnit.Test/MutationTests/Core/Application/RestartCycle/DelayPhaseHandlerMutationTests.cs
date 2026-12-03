using Microsoft.Extensions.Time.Testing;
using Shouldly;
using eBRestarter.Core.Application.RestartCycle.BehavioralComponents.Handlers;
using eBRestarter.Core.Application.RestartCycle.ObjectArchetypes.Enums;

namespace eBRestarter.XUnit.Test.MutationTests.Core.Application.RestartCycle;

/// <summary>
/// The fake clock moves on by one second only after the handler has reported the current second, so no tick
/// gets lost while the handler is still busy.
/// </summary>
[Trait("Category", "Mutation")]
public sealed class DelayPhaseHandlerMutationTests
{
    private static readonly TimeSpan OneSecond = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan WaitTimeout = TimeSpan.FromSeconds(5);

    private readonly FakeTimeProvider _timeProvider = new(new DateTimeOffset(2027, 1, 15, 12, 0, 0, TimeSpan.Zero));
    private readonly List<(RestartTaskState State, int SecondsRemaining)> _reports = [];
    private readonly SemaphoreSlim _reported = new(0);
    private readonly DelayPhaseHandler _sut;

    public DelayPhaseHandlerMutationTests()
    {
        _sut = new DelayPhaseHandler(_timeProvider);
    }

    private void Report(RestartTaskState state, int secondsRemaining)
    {
        lock (_reports)
        {
            _reports.Add((state, secondsRemaining));
        }

        _reported.Release();
    }

    private async Task AdvanceAfterEachReportAsync(Task delay, int seconds)
    {
        for (var second = 0; second < seconds; second++)
        {
            var reported = _reported.WaitAsync(WaitTimeout);
            await Task.WhenAny(reported, delay);
            delay.IsCompleted.ShouldBeFalse($"the delay ended after {second} of {seconds} seconds");
            (await reported).ShouldBeTrue("the delay did not report the remaining seconds");
            _timeProvider.Advance(OneSecond);
        }
    }

    [Fact]
    public async Task ExecuteAsync_ShouldCountDownEverySecondAndFinishAtZero()
    {
        var delay = _sut.ExecuteAsync(RestartTaskState.Cooldown, 3, Report, CancellationToken.None);

        await AdvanceAfterEachReportAsync(delay, 3);
        await delay.WaitAsync(WaitTimeout);

        _reports.ShouldBe(
        [
            (RestartTaskState.Cooldown, 3),
            (RestartTaskState.Cooldown, 2),
            (RestartTaskState.Cooldown, 1),
            (RestartTaskState.Cooldown, 0),
        ]);
    }

    [Fact]
    public async Task ExecuteAsync_ShouldReportZeroOnceAndReturnAtOnce_WhenThereIsNothingToWait()
    {
        await _sut.ExecuteAsync(RestartTaskState.InitialDelay, 0, Report, CancellationToken.None).WaitAsync(WaitTimeout);

        _reports.ShouldHaveSingleItem().ShouldBe((RestartTaskState.InitialDelay, 0));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(3)]
    public async Task ExecuteAsync_ShouldThrowWithoutReporting_WhenAlreadyCancelled(int totalSeconds)
    {
        using var cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();

        await Should.ThrowAsync<OperationCanceledException>(() => _sut.ExecuteAsync(RestartTaskState.Cooldown, totalSeconds, Report, cancellation.Token));

        _reports.ShouldBeEmpty();
    }

    [Fact]
    public async Task ExecuteAsync_ShouldThrow_WhenTheSecondsAreNegative()
    {
        await Should.ThrowAsync<ArgumentOutOfRangeException>(() => _sut.ExecuteAsync(RestartTaskState.Cooldown, -1, Report, CancellationToken.None));

        _reports.ShouldBeEmpty();
    }

    [Fact]
    public async Task ExecuteAsync_ShouldThrow_WhenTheReporterIsMissing()
    {
        await Should.ThrowAsync<ArgumentNullException>(() => _sut.ExecuteAsync(RestartTaskState.Cooldown, 0, null!, CancellationToken.None));
    }
}
