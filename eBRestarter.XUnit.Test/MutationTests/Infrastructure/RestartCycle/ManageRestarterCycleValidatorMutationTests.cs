using Shouldly;
using eBRestarter.Application.Browsers.ObjectArchetypes.Enums;
using eBRestarter.Application.RestartCycle.ObjectArchetypes.DTOs;
using eBRestarter.Domain.Policies;
using eBRestarter.Infrastructure.RestartCycle.BehavioralComponents.Validators;
using FluentValidation.Results;

namespace eBRestarter.XUnit.Test.MutationTests.Infrastructure.RestartCycle;

[Trait("Category", "Mutation")]
public sealed class ManageRestarterCycleValidatorMutationTests
{
    private static readonly ManageRestarterCycleRequest ValidRequest = new(BrowserType.Firefox, "surfer_01", 1, 0, CheckBrowserAliveRoutine: true);

    private readonly ManageRestarterCycleValidator _sut = new();

    public static TheoryData<ManageRestarterCycleRequest, string> InvalidRequests => new()
    {
        { ValidRequest with { BrowserType = (BrowserType)99 }, "A valid browser type must be selected." },
        { ValidRequest with { RuntimeSeconds = 0 }, "Runtime must be greater than 0 seconds." },
        { ValidRequest with { PauseSeconds = -1 }, "Pause time cannot be negative." },
        { ValidRequest with { Username = "surfer name" }, EVisitorUsernamePolicy.RuleDescription },
    };

    [Fact]
    public void Validate_ShouldAcceptTheSmallestValidRequest()
    {
        _sut.Validate(ValidRequest).IsValid.ShouldBeTrue();
    }

    [Theory]
    [MemberData(nameof(InvalidRequests))]
    public void Validate_ShouldReportExactlyTheViolatedRule(ManageRestarterCycleRequest request, string expectedMessage)
    {
        ValidationResult result = _sut.Validate(request);

        result.Errors.ShouldHaveSingleItem().ErrorMessage.ShouldBe(expectedMessage);
    }

    [Fact]
    public void Validate_ShouldRequireAUsername()
    {
        ValidationResult result = _sut.Validate(ValidRequest with { Username = string.Empty });

        result.Errors.Select(error => error.ErrorMessage).ShouldBe(new[] { "A username is required to start the restarter.", EVisitorUsernamePolicy.RuleDescription });
    }
}
