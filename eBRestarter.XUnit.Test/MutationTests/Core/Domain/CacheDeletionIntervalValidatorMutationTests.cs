using Shouldly;
using eBRestarter.Core.Domain.Validators;

namespace eBRestarter.XUnit.Test.MutationTests.Core.Domain;

[Trait("Category", "Mutation")]
public sealed class CacheDeletionIntervalValidatorMutationTests
{
    private readonly CacheDeletionIntervalValidator _sut = new();

    [Theory]
    [InlineData(1)]
    [InlineData(3)]
    [InlineData(7)]
    [InlineData(14)]
    public void IsValidIntervalDays_ShouldReturnTrue_ForTheOfferedIntervals(int days)
    {
        _sut.IsValidIntervalDays(days).ShouldBeTrue();
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(0)]
    [InlineData(2)]
    [InlineData(4)]
    [InlineData(13)]
    [InlineData(15)]
    public void IsValidIntervalDays_ShouldReturnFalse_ForOtherIntervals(int days)
    {
        _sut.IsValidIntervalDays(days).ShouldBeFalse();
    }
}
