using Microsoft.Extensions.Time.Testing;
using Shouldly;
using eBRestarter.Core.Domain.Services;

namespace eBRestarter.XUnit.Test.MutationTests.Core.Domain;

[Trait("Category", "Mutation")]
public sealed class BrowserCleanupScheduleServiceMutationTests
{
    private static readonly DateTime Today = new(2027, 1, 15);

    private readonly BrowserCleanupScheduleService _sut = new(new FakeTimeProvider(new DateTimeOffset(2027, 1, 15, 9, 30, 0, TimeSpan.Zero)));

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void ShouldRunCleanupNow_ShouldReturnFalse_WhenTheCleanupIsDisabled(int intervalDays)
    {
        _sut.ShouldRunCleanupNow(intervalDays, DateTime.MinValue).ShouldBeFalse();
        _sut.ShouldRunCleanupNow(intervalDays, Today).ShouldBeFalse();
    }

    [Theory]
    [InlineData(-3, true)]
    [InlineData(0, true)]
    [InlineData(1, false)]
    public void ShouldRunCleanupNow_ShouldReturnTrue_FromThePlannedDayOn(int daysFromToday, bool expected)
    {
        _sut.ShouldRunCleanupNow(1, Today.AddDays(daysFromToday).AddHours(23)).ShouldBe(expected);
    }

    [Fact]
    public void CalculateNextCleanupDateAfterRun_ShouldAddTheInterval()
    {
        _sut.CalculateNextCleanupDateAfterRun(Today, 7).ShouldBe(new DateTime(2027, 1, 22));
    }
}
