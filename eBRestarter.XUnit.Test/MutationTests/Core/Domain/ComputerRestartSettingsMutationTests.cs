using Microsoft.Extensions.Time.Testing;
using Shouldly;
using eBRestarter.Core.Domain.ValueObjects;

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
        var settings = new ComputerRestartSettings().WithSchedule(3, 4, _timeProvider);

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
        var settings = new ComputerRestartSettings { NextRestartDate = new DateTime(2027, 1, 16, 4, 0, 0) }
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
        var original = new ComputerRestartSettings { ComputerRestartIntervalDays = 2, RestartClockTime = 5 };

        var changed = original.WithNextRestartDate(new DateTime(2027, 2, 1, 5, 0, 0));

        changed.ShouldBe(original with { NextRestartDate = new DateTime(2027, 2, 1, 5, 0, 0) });
    }
}
