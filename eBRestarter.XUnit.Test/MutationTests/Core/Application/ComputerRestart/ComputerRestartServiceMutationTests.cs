using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Testing;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Shouldly;
using eBRestarter.Application.Common.ObjectArchetypes.Constants;
using eBRestarter.Application.Common.Ports.Outbound;
using eBRestarter.Application.ComputerRestart.BehavioralComponents.Services;
using eBRestarter.Application.Platform.Ports.Outbound;
using eBRestarter.Application.Settings.BehavioralComponents.Services;
using eBRestarter.Application.Settings.ObjectArchetypes.Exceptions;
using eBRestarter.Application.Settings.Ports.Outbound;
using eBRestarter.XUnit.Test.MutationTests.Core.TestDoubles;
using eBRestarter.Domain.ValueObjects;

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
    private readonly FakeLogger<ComputerRestartService> _logger = new();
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
        _processControl.ShutdownComputer().Returns(true);
        _store = new SettingsStoreService(_repository);

        _sut = new ComputerRestartService(
            _applicationLifetime,
            _store,
            _logger,
            _processControl,
            _timeProvider);
    }

    public void Dispose()
    {
        _sut.Dispose();
    }

    private static ComputerRestartSettings Schedule(DateTime? nextRestart, int intervalDays = IntervalDays)
    {
        return new()
        {
            ComputerRestartIntervalDays = intervalDays,
            RestartClockTime = RestartHour,
            NextRestartDate = nextRestart,
        };
    }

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
        DateTime expectedNextRestart = Target.AddDays(IntervalDays);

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
        TaskCompletionSource closeAttempted = new(TaskCreationOptions.RunContinuationsAsynchronously);
        int attempts = 0;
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
    public async Task Tick_ShouldKeepTheApplicationRunning_WhenWindowsDoesNotAcceptTheRestart()
    {
        TaskCompletionSource shutdownRequested = new(TaskCreationOptions.RunContinuationsAsynchronously);
        _processControl.ShutdownComputer().Returns(_ =>
        {
            shutdownRequested.TrySetResult();
            return false;
        });
        UseSchedule(Schedule(Target));
        StartSchedulerAt(Target);

        _timeProvider.Clock.Advance(TickInterval);
        await shutdownRequested.Task.WaitAsync(WaitTimeout);
        await _sut.StopSchedulerAsync();

        _applicationLifetime.DidNotReceive().ExitApplication(Arg.Any<int>());
        _logger.Collector.GetSnapshot().Count(entry =>
            entry.Level == LogLevel.Error
            && entry.Id.Id == LogEventIds.RestarterCycle.RestartRebootNotAccepted
            && entry.Exception is null).ShouldBe(1);
        _store.Current.Computer.NextRestartDate.ShouldBe(Target.AddDays(IntervalDays));
    }

    [Fact]
    public async Task Tick_ShouldSkipTheRestart_WhenTheNextDateCannotBeSaved()
    {
        UseSchedule(Schedule(Target));
        _repository.When(repository => repository.SaveConfig(Arg.Any<AppConfig>())).Throw(new InvalidOperationException("locked"));

        await RunSingleTickAtAsync(Target);

        await _processControl.DidNotReceive().CloseAllOpenProgramsAsync(Arg.Any<int>());
        _processControl.DidNotReceive().ShutdownComputer();
        _applicationLifetime.DidNotReceive().ExitApplication(Arg.Any<int>());
        _logger.Collector.GetSnapshot().Count(entry =>
            entry.Level == LogLevel.Error
            && entry.Id.Id == LogEventIds.RestarterCycle.RestartNextDateSaveFailed
            && entry.Exception is SettingsNotSavedException).ShouldBe(1);
        _store.Current.Computer.NextRestartDate.ShouldBe(Target.AddDays(IntervalDays));
    }

    [Fact]
    public async Task Tick_ShouldCheckAgainAtTheNextTick_WhenACheckFails()
    {
        using SemaphoreSlim loads = new(0);
        int calls = 0;
        _repository.LoadConfig().Returns(_ =>
        {
            loads.Release();

            if (Interlocked.Increment(ref calls) <= 2)
            {
                throw new IOException("The configuration is locked.");
            }

            return new AppConfig { Computer = Schedule(Target) };
        });
        StartSchedulerAt(Target);

        for (int tick = 0; tick < 3; tick++)
        {
            _timeProvider.Clock.Advance(TickInterval);
            (await loads.WaitAsync(WaitTimeout)).ShouldBeTrue();
        }

        await _applicationExited.Task.WaitAsync(WaitTimeout);
        await _sut.StopSchedulerAsync();

        _processControl.Received(1).ShutdownComputer();
        IReadOnlyList<FakeLogRecord> records = _logger.Collector.GetSnapshot();
        records.Count(entry =>
            entry.Level == LogLevel.Error
            && entry.Id.Id == LogEventIds.RestarterCycle.RestartCheckFailed
            && entry.Exception is IOException).ShouldBe(1);
        records.Count(entry =>
            entry.Level == LogLevel.Debug
            && entry.Id.Id == LogEventIds.RestarterCycle.RestartCheckFailedRepeated).ShouldBe(1);
    }

    [Fact]
    public async Task Tick_ShouldReportTheFirstFailureOfANewSeriesAsAnError_AfterASuccessfulCheck()
    {
        using SemaphoreSlim loads = new(0);
        TaskCompletionSource saveAttempted = new(TaskCreationOptions.RunContinuationsAsynchronously);
        int calls = 0;
        _repository.LoadConfig().Returns(_ =>
        {
            loads.Release();

            if (Interlocked.Increment(ref calls) == 1)
            {
                throw new IOException("The configuration is locked.");
            }

            return new AppConfig { Computer = Schedule(Target) };
        });
        _repository.When(repository => repository.SaveConfig(Arg.Any<AppConfig>())).Do(_ =>
        {
            saveAttempted.TrySetResult();
            throw new InvalidOperationException("locked");
        });
        StartSchedulerAt(Target.AddHours(-1));

        _timeProvider.Clock.Advance(TickInterval);
        (await loads.WaitAsync(WaitTimeout)).ShouldBeTrue();
        _timeProvider.Clock.Advance(TickInterval);
        (await loads.WaitAsync(WaitTimeout)).ShouldBeTrue();
        _timeProvider.Clock.Advance(TimeSpan.FromHours(2));
        await saveAttempted.Task.WaitAsync(WaitTimeout);
        await _sut.StopSchedulerAsync();

        IReadOnlyList<FakeLogRecord> records = _logger.Collector.GetSnapshot();
        records.Count(entry =>
            entry.Level == LogLevel.Error
            && entry.Id.Id == LogEventIds.RestarterCycle.RestartCheckFailed
            && entry.Exception is IOException).ShouldBe(1);
        records.Count(entry =>
            entry.Level == LogLevel.Error
            && entry.Id.Id == LogEventIds.RestarterCycle.RestartCheckFailed
            && entry.Exception is SettingsNotSavedException).ShouldBe(1);
    }

    [Fact]
    public async Task Tick_ShouldRestart_WhenTheRestartHourDoesNotExistBecauseTheClocksGoForward()
    {
        if (FindSkippedHour() is not { } skippedHour)
        {
            Assert.Skip("The time zone of this machine does not move its clocks forward.");
            return;
        }

        UseSchedule(new ComputerRestartSettings
        {
            ComputerRestartIntervalDays = IntervalDays,
            RestartClockTime = skippedHour.Hour,
            NextRestartDate = skippedHour.Date,
        });

        // The hour after the skipped one starts at the same instant as the skipped hour would have.
        await RunSingleTickAtAsync(skippedHour.AddHours(1).AddMinutes(1));

        _processControl.Received(1).ShutdownComputer();
        _store.Current.Computer.NextRestartDate.ShouldBe(skippedHour.Date.AddDays(IntervalDays).AddHours(skippedHour.Hour));
    }

    private static DateTime? FindSkippedHour()
    {
        for (DateTime hour = new(2027, 1, 1, 1, 0, 0); hour.Year == 2027; hour = hour.AddHours(1))
        {
            if (hour.Hour is >= ComputerRestartSettings.EarliestRestartHour and < ComputerRestartSettings.LatestRestartHour
                && TimeZoneInfo.Local.IsInvalidTime(hour)
                && !TimeZoneInfo.Local.IsInvalidTime(hour.AddHours(1)))
            {
                return hour;
            }
        }

        return null;
    }

    [Fact]
    public async Task StopSchedulerAsync_ShouldWaitUntilARunningRestartSequenceHasFinished()
    {
        TaskCompletionSource closing = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource closeStarted = new(TaskCreationOptions.RunContinuationsAsynchronously);
        _processControl.CloseAllOpenProgramsAsync(Arg.Any<int>()).Returns(_ =>
        {
            closeStarted.TrySetResult();
            return closing.Task;
        });
        UseSchedule(Schedule(Target));
        StartSchedulerAt(Target);
        _timeProvider.Clock.Advance(TickInterval);
        await closeStarted.Task.WaitAsync(WaitTimeout);

        Task stopping = _sut.StopSchedulerAsync();
        bool stoppedBeforeTheSequenceFinished = stopping.IsCompleted;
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
