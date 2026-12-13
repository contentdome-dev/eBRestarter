using Shouldly;
using eBRestarter.Application.Settings.ObjectArchetypes.Exceptions;

namespace eBRestarter.XUnit.Test.MutationTests.Core.Application.Settings;

[Trait("Category", "Mutation")]
public sealed class SettingsNotSavedExceptionMutationTests
{
    [Fact]
    public void Constructor_ShouldDescribeTheProblem_WhenNoMessageIsGiven()
    {
        new SettingsNotSavedException().Message.ShouldContain("could not be written");
    }

    [Fact]
    public void Constructor_ShouldKeepTheMessageAndTheCause()
    {
        IOException cause = new("locked");

        SettingsNotSavedException exception = new("not saved", cause);

        exception.Message.ShouldBe("not saved");
        exception.InnerException.ShouldBeSameAs(cause);
    }
}
