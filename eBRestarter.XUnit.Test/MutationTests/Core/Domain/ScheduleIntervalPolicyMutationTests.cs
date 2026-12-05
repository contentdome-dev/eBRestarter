using Shouldly;
using eBRestarter.Core.Domain.Policies;

namespace eBRestarter.XUnit.Test.MutationTests.Core.Domain;

[Trait("Category", "Mutation")]
public sealed class ScheduleIntervalPolicyMutationTests
{
    [Theory]
    [InlineData(0, true)]
    [InlineData(1, true)]
    [InlineData(3, true)]
    [InlineData(7, true)]
    [InlineData(14, true)]
    [InlineData(-1, false)]
    [InlineData(2, false)]
    [InlineData(5, false)]
    [InlineData(15, false)]
    public void IsSupported_ShouldOnlyAcceptTheOfferedIntervals(int days, bool expected)
    {
        ScheduleIntervalPolicy.IsSupported(days).ShouldBe(expected);
    }

    [Theory]
    [InlineData(int.MinValue, 0)]
    [InlineData(-1, 0)]
    [InlineData(0, 0)]
    [InlineData(1, 1)]
    [InlineData(2, 3)]
    [InlineData(3, 3)]
    [InlineData(4, 7)]
    [InlineData(7, 7)]
    [InlineData(8, 14)]
    [InlineData(14, 14)]
    [InlineData(15, 14)]
    [InlineData(int.MaxValue, 14)]
    public void ToSupported_ShouldReturnTheNextOfferedInterval_AndNeverAShorterOne(int days, int expected)
    {
        ScheduleIntervalPolicy.ToSupported(days).ShouldBe(expected);
    }
}
