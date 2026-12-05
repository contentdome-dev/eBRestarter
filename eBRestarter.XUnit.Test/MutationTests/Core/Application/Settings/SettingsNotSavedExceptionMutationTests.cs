using Shouldly;
using eBRestarter.Core.Application.Settings.ObjectArchetypes.Exceptions;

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
        var cause = new IOException("locked");

        var exception = new SettingsNotSavedException("not saved", cause);

        exception.Message.ShouldBe("not saved");
        exception.InnerException.ShouldBeSameAs(cause);
    }
}
