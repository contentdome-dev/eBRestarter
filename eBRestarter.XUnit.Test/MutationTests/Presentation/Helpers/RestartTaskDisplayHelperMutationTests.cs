using Shouldly;
using eBRestarter.Presentation.BehavioralComponents.Helpers;

namespace eBRestarter.XUnit.Test.MutationTests.Presentation.Helpers;

[Trait("Category", "Mutation")]
public sealed class RestartTaskDisplayHelperMutationTests
{
    [Theory]
    [InlineData(true, 1.0)]
    [InlineData(false, 0.45)]
    public void CountdownOpacity_ShouldDimTheCountdown_WhileTheAgentIsStopped(bool isActive, double expected)
    {
        RestartTaskDisplayHelper.CountdownOpacity(isActive).ShouldBe(expected);
    }

    [Theory]
    [InlineData(true, "\uE71A")]
    [InlineData(false, "\uE768")]
    public void StartStopGlyph_ShouldShowStopWhileRunningAndPlayWhileStopped(bool isActive, string expected)
    {
        RestartTaskDisplayHelper.StartStopGlyph(isActive).ShouldBe(expected);
    }

    [Theory]
    [InlineData(true, "Stop")]
    [InlineData(false, "Start")]
    public void StartStopLabel_ShouldOfferTheActionThatIsPossible(bool isActive, string expected)
    {
        RestartTaskDisplayHelper.StartStopLabel(isActive, "Start", "Stop").ShouldBe(expected);
    }
}
