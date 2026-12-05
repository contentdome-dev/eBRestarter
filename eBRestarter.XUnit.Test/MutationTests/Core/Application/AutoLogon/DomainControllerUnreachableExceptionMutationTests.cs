using Shouldly;
using eBRestarter.Core.Application.AutoLogon.ObjectArchetypes.Exceptions;

namespace eBRestarter.XUnit.Test.MutationTests.Core.Application.AutoLogon;

[Trait("Category", "Mutation")]
public sealed class DomainControllerUnreachableExceptionMutationTests
{
    [Fact]
    public void Constructor_ShouldDescribeTheProblem_WhenNoMessageIsGiven()
    {
        new DomainControllerUnreachableException().Message.ShouldContain("domain controller");
    }

    [Fact]
    public void Constructor_ShouldKeepTheMessageAndTheCause()
    {
        var cause = new InvalidOperationException("server down");

        var exception = new DomainControllerUnreachableException("unreachable", cause);

        exception.Message.ShouldBe("unreachable");
        exception.InnerException.ShouldBeSameAs(cause);
    }
}
