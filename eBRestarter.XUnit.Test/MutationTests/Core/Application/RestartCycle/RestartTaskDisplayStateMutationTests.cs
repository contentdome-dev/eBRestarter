using Shouldly;
using eBRestarter.Application.RestartCycle.ObjectArchetypes.DTOs;

namespace eBRestarter.XUnit.Test.MutationTests.Core.Application.RestartCycle;

[Trait("Category", "Mutation")]
public sealed class RestartTaskDisplayStateMutationTests
{
    [Fact]
    public void Constructor_ShouldShowNoUserAndNoBrowser()
    {
        RestartTaskDisplayState state = new();

        state.Username.ShouldBe(string.Empty);
        state.SelectedBrowser.ShouldBe(string.Empty);
        state.NextCleanupDate.ShouldBeNull();
    }
}
