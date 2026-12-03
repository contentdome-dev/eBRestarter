using NSubstitute;
using Shouldly;
using eBRestarter.Core.Application.Common.Ports.Outbound;
using eBRestarter.Core.Application.ComputerRestart.BehavioralComponents.Services;
using eBRestarter.Core.Application.Platform.Ports.Outbound;
using eBRestarter.Core.Application.Settings.BehavioralComponents.Services;
using eBRestarter.Core.Application.Settings.Ports.Outbound;
using eBRestarter.Core.Domain.ValueObjects;
using eBRestarter.XUnit.Test.MutationTests.Core.TestDoubles;

namespace eBRestarter.XUnit.Test.MutationTests.Core.Application.ComputerRestart;

/// <summary>
/// The process and lifetime ports are substitutes, so nothing is closed, shut down or exited. The clock uses the
/// machine's time zone and dates in mid-January, far from daylight saving changes. A tick has been evaluated once
/// the configuration was loaded and <see cref="ComputerRestartService.StopSchedulerAsync"/> has returned.
/// </summary>
[Trait("Category", "Mutation")]
public sealed class ComputerRestartServiceMutationTests : IDisposable
{
    private const int CloseTimeoutMilliseconds = 30000;
    private const int IntervalDays = 2;
    private const int RestartHour = 3;

    private static readonly DateTime Target = new(2027, 1, 15, RestartHour, 0, 0);
    private static readonly TimeSpan TickInterval = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan WaitTimeout = TimeSpan.FromSeconds(5);

    private readonly IOutboundPortApplicationLifetime _applicationLifetime = Substitute.For<IOutboundPortApplicationLifetime>();
    private readonly IOutboundPortOsProcessControl _processControl = Substitute.For<IOutboundPortOsProcessControl>();
    private readonly IOutboundPortEVisitorConfigRepository _repository = Substitute.For<IOutboundPortEVisitorConfigRepository>();
    private readonly TrackingTimeProvider _timeProvider = new();
    private readonly TaskCompletionSource _configLoaded = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly TaskCompletionSource _applicationExited = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly SettingsStoreService _store;
    private readonly ComputerRestartService _sut;

    public ComputerRestartServiceMutationTests()
    {
        _applicationLifetime.When(lifetime => lifetime.ExitApplication(Arg.Any<int>())).Do(_ => _applicationExited.TrySetResult());
        _store = new SettingsStoreService(_repository);

        _sut = new ComputerRestartService(
            _applicationLifetime,
            _store,
            Substitute.For<IOutboundPortApplicationLogger<ComputerRestartService>>(),
            _processControl,
            _timeProvider);
    }

    public void Dispose() => _sut.Dispose();

    private static ComputerRestartSettings Schedule(DateTime? nextRestart, int intervalDays = IntervalDays) => new()
    {
        ComputerRestartIntervalDays = intervalDays,
        RestartClockTime = RestartHour,
        NextRestartDate = nextRestart,
    };

    private void UseSchedule(ComputerRestartSettings computer)
    {
        _repository.LoadConfig().Returns(_ =>
        {
            _configLoaded.TrySetResult();
            return new AppConfig { Computer = computer };
        });
    }

    private void StartSchedulerAt(DateTime firstTickLocalTime)
    {
        _timeProvider.SetLocalTime(firstTickLocalTime - TickInterval);
        _sut.StartScheduler();
    }

    private async Task RunSingleTickAtAsync(DateTime localTime)
    {
        StartSchedulerAt(localTime);

        _timeProvider.Clock.Advance(TickInterval);
        await _configLoaded.Task.WaitAsync(WaitTimeout);
        await _sut.StopSchedulerAsync();
    }

    private void ShouldNotHaveRestarted()
    {
        _processControl.ReceivedCalls().ShouldBeEmpty();
        _applicationLifetime.ReceivedCalls().ShouldBeEmpty();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(10)]
    [InlineData(299)]
    [InlineData(300)]
    public async Task Tick_ShouldSaveTheNextDateAndThenRestart_WhenTheTargetSlotIsReached(int secondsAfterTarget)
    {
        UseSchedule(Schedule(Target));
        var expectedNextRestart = Target.AddDays(IntervalDays);

        await RunSingleTickAtAsync(Target.AddSeconds(secondsAfterTarget));

        _store.Current.Computer.NextRestartDate.ShouldBe(expectedNextRestart);
        Received.InOrder(() =>
        {
            _repository.SaveConfig(Arg.Is<AppConfig>(config => config.Computer.NextRestartDate == expectedNextRestart));
            _processControl.CloseAllOpenProgramsAsync(CloseTimeoutMilliseconds);
            _processControl.ShutdownComputer();
            _applicationLifetime.ExitApplication(0);
        });
        _processControl.Received(1).ShutdownComputer();
        _applicationLifetime.Received(1).ExitApplication(Arg.Any<int>());
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(-30)]
    [InlineData(-3600)]
    [InlineData(-86400)]
    public async Task Tick_ShouldDoNothing_WhenTheTargetSlotIsStillAhead(int secondsAfterTarget)
    {
        UseSchedule(Schedule(Target));

        await RunSingleTickAtAsync(Target.AddSeconds(secondsAfterTarget));

        ShouldNotHaveRestarted();
        _repository.DidNotReceive().SaveConfig(Arg.Any<AppConfig>());
        _store.Current.Computer.NextRestartDate.ShouldBe(Target);
    }

    [Theory]
    [InlineData(301, 2)]
    [InlineData(7 * 3600, 2)]
    [InlineData(23 * 3600, 1)]
    [InlineData((24 * 3600) + 1800, 3)]
    public async Task Tick_ShouldScheduleTheNextSlotWithoutRestart_WhenTheTargetSlotWasMissed(int secondsAfterTarget, int expectedDaysAfterTarget)
    {
        UseSchedule(Schedule(Target));

        await RunSingleTickAtAsync(Target.AddSeconds(secondsAfterTarget));

        ShouldNotHaveRestarted();
        _store.Current.Computer.NextRestartDate.ShouldBe(Target.AddDays(expectedDaysAfterTarget));
        _repository.Received(1).SaveConfig(Arg.Any<AppConfig>());
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public async Task Tick_ShouldDoNothing_WhenTheRestartIsDisabled(int intervalDays)
    {
        UseSchedule(Schedule(Target, intervalDays));

        await RunSingleTickAtAsync(Target);

        ShouldNotHaveRestarted();
        _repository.DidNotReceive().SaveConfig(Arg.Any<AppConfig>());
    }

    [Fact]
    public async Task Tick_ShouldWaitForADate_WhenNoRestartIsScheduledYet()
    {
        UseSchedule(Schedule(nextRestart: null));
        StartSchedulerAt(Target - TickInterval);

        _timeProvider.Clock.Advance(TickInterval);
        await _configLoaded.Task.WaitAsync(WaitTimeout);
        _store.Update(config => config with { Computer = config.Computer.WithNextRestartDate(Target) });
        _timeProvider.Clock.Advance(TickInterval);
        await _applicationExited.Task.WaitAsync(WaitTimeout);
        await _sut.StopSchedulerAsync();

        _processControl.Received(1).ShutdownComputer();
        _store.Current.Computer.NextRestartDate.ShouldBe(Target.AddDays(IntervalDays));
    }

    [Fact]
    public async Task Tick_ShouldKeepTheSchedulerRunning_WhenTheRestartSequenceFails()
    {
        var closeAttempted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var attempts = 0;
        _processControl.CloseAllOpenProgramsAsync(Arg.Any<int>()).Returns(_ =>
        {
            if (Interlocked.Increment(ref attempts) > 1)
            {
                return Task.CompletedTask;
            }

            closeAttempted.TrySetResult();
            return Task.FromException(new InvalidOperationException("Closing the programs failed."));
        });
        UseSchedule(Schedule(Target));
        StartSchedulerAt(Target);

        _timeProvider.Clock.Advance(TickInterval);
        await closeAttempted.Task.WaitAsync(WaitTimeout);
        _processControl.DidNotReceive().ShutdownComputer();
        _store.Update(config => config with { Computer = config.Computer.WithNextRestartDate(Target) });
        _timeProvider.Clock.Advance(TickInterval);
        await _applicationExited.Task.WaitAsync(WaitTimeout);
        await _sut.StopSchedulerAsync();

        await _processControl.Received(2).CloseAllOpenProgramsAsync(CloseTimeoutMilliseconds);
        _processControl.Received(1).ShutdownComputer();
        _applicationLifetime.Received(1).ExitApplication(0);
    }

    [Fact]
    public async Task StopSchedulerAsync_ShouldWaitUntilARunningRestartSequenceHasFinished()
    {
        var closing = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var closeStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _processControl.CloseAllOpenProgramsAsync(Arg.Any<int>()).Returns(_ =>
        {
            closeStarted.TrySetResult();
            return closing.Task;
        });
        UseSchedule(Schedule(Target));
        StartSchedulerAt(Target);
        _timeProvider.Clock.Advance(TickInterval);
        await closeStarted.Task.WaitAsync(WaitTimeout);

        var stopping = _sut.StopSchedulerAsync();
        var stoppedBeforeTheSequenceFinished = stopping.IsCompleted;
        closing.SetResult();
        await stopping.WaitAsync(WaitTimeout);

        stoppedBeforeTheSequenceFinished.ShouldBeFalse();
        _processControl.Received(1).ShutdownComputer();
        _applicationLifetime.Received(1).ExitApplication(0);
    }

    [Fact]
    public void StartScheduler_ShouldNotStartASecondSchedule_WhenItIsAlreadyRunning()
    {
        _sut.StartScheduler();
        _sut.StartScheduler();

        _timeProvider.CreatedTimerCount.ShouldBe(1);
    }

    [Fact]
    public async Task StopSchedulerAsync_ShouldReleaseTheTimer()
    {
        _sut.StartScheduler();

        await _sut.StopSchedulerAsync();

        _timeProvider.CreatedTimerCount.ShouldBe(1);
        _timeProvider.ActiveTimerCount.ShouldBe(0);
    }

    [Fact]
    public void Dispose_ShouldReleaseTheTimer()
    {
        _sut.StartScheduler();

        _sut.Dispose();

        _timeProvider.ActiveTimerCount.ShouldBe(0);
    }

    [Fact]
    public void Dispose_ShouldNotThrow_WhenCalledTwiceOnARunningScheduler()
    {
        _sut.StartScheduler();
        _sut.Dispose();

        Should.NotThrow(_sut.Dispose);
    }
}
