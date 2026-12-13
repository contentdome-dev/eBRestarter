using Shouldly;
using eBRestarter.Application.Common.ObjectArchetypes.DTOs;

namespace eBRestarter.XUnit.Test.MutationTests.Core.Application.Common;

[Trait("Category", "Mutation")]
public sealed class ValidationResultMutationTests
{
    [Fact]
    public void Fail_ShouldBeInvalidAndKeepEveryMessageInOrder_WhenGivenSeveralMessages()
    {
        string[] messages = ["Username missing.", "Runtime too short."];

        ValidationResult result = ValidationResult.Fail(messages);

        result.IsValid.ShouldBeFalse();
        result.Errors.Select(error => error.ErrorMessage).ToArray().ShouldBe(messages);
    }

    [Fact]
    public void Fail_ShouldBeInvalidWithTheMessage_WhenGivenOneMessage()
    {
        ValidationResult result = ValidationResult.Fail("Username missing.");

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldHaveSingleItem().ErrorMessage.ShouldBe("Username missing.");
    }

    [Fact]
    public void Success_ShouldBeValidWithoutErrors()
    {
        ValidationResult result = ValidationResult.Success();

        result.IsValid.ShouldBeTrue();
        result.Errors.ShouldBeEmpty();
    }
}
