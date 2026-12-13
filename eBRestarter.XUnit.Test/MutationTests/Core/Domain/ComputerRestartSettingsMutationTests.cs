using Microsoft.Extensions.Time.Testing;
using Shouldly;
using eBRestarter.Domain.ValueObjects;

namespace eBRestarter.XUnit.Test.MutationTests.Core.Domain;

[Trait("Category", "Mutation")]
public sealed class ComputerRestartSettingsMutationTests
{
    private readonly FakeTimeProvider _timeProvider = new(new DateTimeOffset(2027, 1, 15, 22, 45, 0, TimeSpan.Zero));

    [Theory]
    [InlineData(-1, false)]
    [InlineData(0, false)]
    [InlineData(1, true)]
    [InlineData(7, true)]
    public void IsEnabled_ShouldBeTrue_OnlyForAPositiveInterval(int intervalDays, bool expected)
    {
        new ComputerRestartSettings { ComputerRestartIntervalDays = intervalDays }.IsEnabled.ShouldBe(expected);
    }

    [Fact]
    public void WithSchedule_ShouldScheduleTheRestartIntervalDaysFromTodayAtTheGivenHour()
    {
        ComputerRestartSettings settings = new ComputerRestartSettings().WithSchedule(3, 4, _timeProvider);

        settings.ComputerRestartIntervalDays.ShouldBe(3);
        settings.RestartClockTime.ShouldBe(4);
        settings.NextRestartDate.ShouldBe(new DateTime(2027, 1, 18, 4, 0, 0));
        settings.IsEnabled.ShouldBeTrue();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-3)]
    public void WithSchedule_ShouldDisableTheRestart_WhenTheIntervalIsNotPositive(int intervalDays)
    {
        ComputerRestartSettings settings = new ComputerRestartSettings { NextRestartDate = new DateTime(2027, 1, 16, 4, 0, 0) }
            .WithSchedule(intervalDays, 4, _timeProvider);

        settings.ComputerRestartIntervalDays.ShouldBe(0);
        settings.RestartClockTime.ShouldBe(4);
        settings.NextRestartDate.ShouldBeNull();
        settings.IsEnabled.ShouldBeFalse();
    }

    [Fact]
    public void WithSchedule_ShouldThrow_WhenTheTimeProviderIsMissing()
    {
        Should.Throw<ArgumentNullException>(() => new ComputerRestartSettings().WithSchedule(3, 4, null!));
    }

    [Fact]
    public void WithNextRestartDate_ShouldOnlyChangeTheDate()
    {
        ComputerRestartSettings original = new() { ComputerRestartIntervalDays = 2, RestartClockTime = 5 };

        ComputerRestartSettings changed = original.WithNextRestartDate(new DateTime(2027, 2, 1, 5, 0, 0));

        changed.ShouldBe(original with { NextRestartDate = new DateTime(2027, 2, 1, 5, 0, 0) });
    }

    [Fact]
    public void RestartClockTime_ShouldStartAtTheEarliestOfferedHour()
    {
        new ComputerRestartSettings().RestartClockTime.ShouldBe(ComputerRestartSettings.EarliestRestartHour);
    }

    [Theory]
    [InlineData(-5, 0, 0, 1)]
    [InlineData(2, 0, 3, 1)]
    [InlineData(7, 1, 7, 1)]
    [InlineData(30, 23, 14, 23)]
    [InlineData(3, 24, 3, 23)]
    [InlineData(1, 12, 1, 12)]
    public void Normalize_ShouldMoveIntervalAndHourIntoTheOfferedRanges(int intervalDays, int hour, int expectedInterval, int expectedHour)
    {
        DateTime nextRestart = new(2027, 2, 1, 4, 0, 0);

        ComputerRestartSettings normalized = new ComputerRestartSettings
        {
            ComputerRestartIntervalDays = intervalDays,
            RestartClockTime = hour,
            NextRestartDate = nextRestart,
        }.Normalize();

        normalized.ComputerRestartIntervalDays.ShouldBe(expectedInterval);
        normalized.RestartClockTime.ShouldBe(expectedHour);
        normalized.NextRestartDate.ShouldBe(nextRestart);
    }
}
