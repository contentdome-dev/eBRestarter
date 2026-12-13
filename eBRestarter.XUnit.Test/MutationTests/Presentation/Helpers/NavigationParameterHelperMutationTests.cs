using Shouldly;
using eBRestarter.Presentation.BehavioralComponents.Helpers;
using eBRestarter.XUnit.Test.MutationTests.Presentation.TestDoubles;

namespace eBRestarter.XUnit.Test.MutationTests.Presentation.Helpers;

[Trait("Category", "Mutation")]
public sealed class NavigationParameterHelperMutationTests
{
    [Theory]
    [InlineData(2, 2)]
    [InlineData(-1, -1)]
    [InlineData("1", 1)]
    [InlineData(" 2 ", 2)]
    [InlineData("-1", -1)]
    public void TryGetIndex_ShouldReadANumberOrANumericText(object parameter, int expected)
    {
        using CultureScope culture = CultureScope.Invariant();

        NavigationParameterHelper.TryGetIndex(parameter, out int index).ShouldBeTrue();

        index.ShouldBe(expected);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("Options")]
    [InlineData(2L)]
    [InlineData(2.0)]
    public void TryGetIndex_ShouldRefuse_WhenTheParameterIsNoIndex(object? parameter)
    {
        using CultureScope culture = CultureScope.Invariant();

        NavigationParameterHelper.TryGetIndex(parameter, out int index).ShouldBeFalse();

        index.ShouldBe(0);
    }
}
