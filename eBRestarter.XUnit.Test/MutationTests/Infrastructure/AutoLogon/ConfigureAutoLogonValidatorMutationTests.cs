using Shouldly;
using eBRestarter.Application.AutoLogon.ObjectArchetypes.DTOs;
using eBRestarter.Infrastructure.AutoLogon.BehavioralComponents.Validators;
using FluentValidation.Results;

namespace eBRestarter.XUnit.Test.MutationTests.Infrastructure.AutoLogon;

/// <summary>
/// Only the validator is exercised; no credential is checked and the Windows logon is never changed.
/// </summary>
[Trait("Category", "Mutation")]
public sealed class ConfigureAutoLogonValidatorMutationTests
{
    private readonly ConfigureAutoLogonValidator _sut = new();

    [Fact]
    public void Validate_ShouldAcceptAnActivationWithUsernameAndPassword()
    {
        _sut.Validate(new ConfigureAutoLogonRequest(IsDeactivateAction: false, Username: "user", Password: "secret")).IsValid.ShouldBeTrue();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void Validate_ShouldRequireAUsername_WhenActivating(string? username)
    {
        ValidationResult result = _sut.Validate(new ConfigureAutoLogonRequest(IsDeactivateAction: false, Username: username, Password: "secret"));

        result.Errors.ShouldHaveSingleItem().ErrorMessage.ShouldBe("Username is required when activating AutoLogon.");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void Validate_ShouldRequireAPassword_WhenActivating(string? password)
    {
        ValidationResult result = _sut.Validate(new ConfigureAutoLogonRequest(IsDeactivateAction: false, Username: "user", Password: password));

        result.Errors.ShouldHaveSingleItem().ErrorMessage.ShouldBe("Password is required when activating AutoLogon.");
    }

    [Fact]
    public void Validate_ShouldAcceptADeactivationWithoutCredentials()
    {
        _sut.Validate(new ConfigureAutoLogonRequest(IsDeactivateAction: true)).IsValid.ShouldBeTrue();
    }
}
