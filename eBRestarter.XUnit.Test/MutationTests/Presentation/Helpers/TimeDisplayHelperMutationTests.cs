using System.Globalization;
using Shouldly;
using eBRestarter.Presentation.BehavioralComponents.Helpers;
using eBRestarter.XUnit.Test.MutationTests.Presentation.TestDoubles;

namespace eBRestarter.XUnit.Test.MutationTests.Presentation.Helpers;

[Trait("Category", "Mutation")]
public sealed class TimeDisplayHelperMutationTests
{
    [Theory]
    [InlineData(0, "00:00:00")]
    [InlineData(59, "00:00:59")]
    [InlineData(3661, "01:01:01")]
    [InlineData(86399, "23:59:59")]
    [InlineData(-1, "00:00:00")]
    [InlineData(int.MinValue, "00:00:00")]
    public void FormatDuration_ShouldShowSecondsAsHoursMinutesAndSeconds(int seconds, string expected)
    {
        using CultureScope culture = CultureScope.Invariant();

        TimeDisplayHelper.FormatDuration(seconds).ShouldBe(expected);
    }

    [Theory]
    [InlineData(86400, "24:00:00")]
    [InlineData(86400 + 3661, "25:01:01")]
    [InlineData(100 * 3600 + 59, "100:00:59")]
    public void FormatDuration_ShouldCountTheHoursOnPastADay(int seconds, string expected)
    {
        using CultureScope culture = CultureScope.Invariant();

        TimeDisplayHelper.FormatDuration(seconds).ShouldBe(expected);
    }

    [Fact]
    public void FormatDuration_ShouldShowATimeSpan()
    {
        using CultureScope culture = CultureScope.Invariant();

        TimeDisplayHelper.FormatDuration(new TimeSpan(2, 3, 4)).ShouldBe("02:03:04");
    }

    [Fact]
    public void FormatDuration_ShouldShowATimeSpanOfSeveralDays()
    {
        using CultureScope culture = CultureScope.Invariant();

        TimeDisplayHelper.FormatDuration(new TimeSpan(2, 1, 2, 3)).ShouldBe("49:02:03");
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(0)]
    public void FormatDuration_ShouldShowZero_ForATimeSpanThatIsNotPositive(int seconds)
    {
        using CultureScope culture = CultureScope.Invariant();

        TimeDisplayHelper.FormatDuration(TimeSpan.FromSeconds(seconds)).ShouldBe("00:00:00");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("3600")]
    [InlineData(3600L)]
    [InlineData(3600.0)]
    public void FormatDuration_ShouldShowZero_ForValuesThatAreNoSecondsOrTimeSpan(object? value)
    {
        using CultureScope culture = CultureScope.Invariant();

        TimeDisplayHelper.FormatDuration(value).ShouldBe("00:00:00");
    }

    [Theory]
    [InlineData(0, "00:00")]
    [InlineData(3, "03:00")]
    [InlineData(23, "23:00")]
    public void FormatFullHour_ShouldShowTheHourWithTwoDigits(int hour, string expected)
    {
        using CultureScope culture = new(new CultureInfo("de-DE"));

        TimeDisplayHelper.FormatFullHour(hour).ShouldBe(expected);
    }
}
