using Microsoft.Extensions.Time.Testing;
using Shouldly;
using eBRestarter.Application.ComputerRestart.UseCases;
using eBRestarter.Domain.ValueObjects;
using eBRestarter.XUnit.Test.Shared.TestDoubles;

namespace eBRestarter.XUnit.Test.MutationTests.Core.Application.ComputerRestart;

[Trait("Category", "Mutation")]
public sealed class ScheduleComputerRestartUseCaseMutationTests
{
    private static readonly DateTime ScheduledRestart = new(2027, 1, 16, 4, 0, 0);

    private readonly FakeTimeProvider _timeProvider = new(new DateTimeOffset(2027, 1, 15, 10, 0, 0, TimeSpan.Zero));

    private (ScheduleComputerRestartUseCase UseCase, InMemoryAppConfigRepository Repository) Create(int intervalDays = 1, int restartHour = 4)
    {
        (eBRestarter.Application.Settings.BehavioralComponents.Services.SettingsStoreService? store, InMemoryAppConfigRepository? repository) = InMemoryAppConfigRepository.CreateStore(new AppConfig
        {
            Computer = new ComputerRestartSettings
            {
                ComputerRestartIntervalDays = intervalDays,
                RestartClockTime = restartHour,
                NextRestartDate = ScheduledRestart,
            },
        });

        return (new ScheduleComputerRestartUseCase(store, _timeProvider), repository);
    }

    [Fact]
    public void UpdateSchedule_ShouldKeepTheScheduledDate_WhenNothingChanged()
    {
        (ScheduleComputerRestartUseCase? sut, InMemoryAppConfigRepository? repository) = Create(intervalDays: 1, restartHour: 4);

        ComputerRestartSettings settings = sut.UpdateSchedule(1, 4);

        settings.NextRestartDate.ShouldBe(ScheduledRestart);
        repository.SaveCount.ShouldBe(0);
    }

    [Theory]
    [InlineData(3, 4, 2027, 1, 18, 4)]
    [InlineData(1, 6, 2027, 1, 16, 6)]
    [InlineData(2, 22, 2027, 1, 17, 22)]
    public void UpdateSchedule_ShouldScheduleANewRestart_WhenIntervalOrHourChanged(int intervalDays, int restartHour, int year, int month, int day, int hour)
    {
        (ScheduleComputerRestartUseCase? sut, InMemoryAppConfigRepository? repository) = Create(intervalDays: 1, restartHour: 4);

        ComputerRestartSettings settings = sut.UpdateSchedule(intervalDays, restartHour);

        settings.ComputerRestartIntervalDays.ShouldBe(intervalDays);
        settings.RestartClockTime.ShouldBe(restartHour);
        settings.NextRestartDate.ShouldBe(new DateTime(year, month, day, hour, 0, 0));
        repository.SaveCount.ShouldBe(1);
        repository.Stored.Computer.ShouldBe(settings);
    }

    [Theory]
    [InlineData(-5, 1)]
    [InlineData(0, 1)]
    [InlineData(24, 23)]
    [InlineData(30, 23)]
    public void UpdateSchedule_ShouldKeepTheHourBetweenOneAndTwentyThree(int requestedHour, int expectedHour)
    {
        (ScheduleComputerRestartUseCase? sut, InMemoryAppConfigRepository _) = Create(intervalDays: 1, restartHour: 12);

        ComputerRestartSettings settings = sut.UpdateSchedule(2, requestedHour);

        settings.RestartClockTime.ShouldBe(expectedHour);
        settings.NextRestartDate.ShouldBe(new DateTime(2027, 1, 17, expectedHour, 0, 0));
    }

    [Fact]
    public void UpdateSchedule_ShouldKeepTheScheduledDate_WhenTheClampedHourIsUnchanged()
    {
        (ScheduleComputerRestartUseCase? sut, InMemoryAppConfigRepository? repository) = Create(intervalDays: 1, restartHour: 23);

        sut.UpdateSchedule(1, 25).NextRestartDate.ShouldBe(ScheduledRestart);
        repository.SaveCount.ShouldBe(0);
    }

    [Fact]
    public void UpdateSchedule_ShouldRemoveTheRestart_WhenTheIntervalIsSetToZero()
    {
        (ScheduleComputerRestartUseCase? sut, InMemoryAppConfigRepository? repository) = Create(intervalDays: 1, restartHour: 4);

        ComputerRestartSettings settings = sut.UpdateSchedule(0, 4);

        settings.IsEnabled.ShouldBeFalse();
        settings.NextRestartDate.ShouldBeNull();
        repository.Stored.Computer.NextRestartDate.ShouldBeNull();
    }
}
