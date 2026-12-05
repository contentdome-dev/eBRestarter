using System;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Shouldly;
using Xunit;
using eBRestarter.Core.Application.AutoLogon.ObjectArchetypes.DTOs;
using eBRestarter.Core.Application.AutoLogon.ObjectArchetypes.Exceptions;
using eBRestarter.Core.Application.AutoLogon.Ports.Outbound;
using eBRestarter.Core.Application.AutoLogon.UseCases;
using eBRestarter.Core.Application.Common.ObjectArchetypes.Constants;
using eBRestarter.Core.Application.Common.ObjectArchetypes.DTOs;
using eBRestarter.Core.Application.Common.Ports.Outbound;
using eBRestarter.Core.Application.SystemInfo.Ports.Outbound;

namespace eBRestarter.XUnit.Test.UnitTests.Core.Application.UseCases;

[Trait("Category", "Unit")]
public class ConfigureAutoLogonUseCaseTests
{
    private readonly IOutboundPortOsAutoLogonRepository _mockAutoLogonPort;
    private readonly IOutboundPortCredentialValidationProvider _mockCredentialValidationPort;
    private readonly IOutboundPortApplicationLogger<ConfigureAutoLogonUseCase> _mockLogger;
    private readonly IOutboundPortSystemInfoProvider _mockSystemInfoPort;
    private readonly IOutboundPortApplicationValidator<ConfigureAutoLogonRequest> _mockValidator;
    private readonly ConfigureAutoLogonUseCase _sut;

    public ConfigureAutoLogonUseCaseTests()
    {
        _mockAutoLogonPort = Substitute.For<IOutboundPortOsAutoLogonRepository>();
        _mockCredentialValidationPort = Substitute.For<IOutboundPortCredentialValidationProvider>();
        _mockLogger = Substitute.For<IOutboundPortApplicationLogger<ConfigureAutoLogonUseCase>>();
        _mockSystemInfoPort = Substitute.For<IOutboundPortSystemInfoProvider>();
        _mockValidator = Substitute.For<IOutboundPortApplicationValidator<ConfigureAutoLogonRequest>>();

        _mockValidator.Validate(Arg.Any<ConfigureAutoLogonRequest>()).Returns(ValidationResult.Success());
        _mockSystemInfoPort.IsUserAdministrator().Returns(true);

        _sut = new ConfigureAutoLogonUseCase(
            _mockAutoLogonPort,
            _mockCredentialValidationPort,
            _mockLogger,
            _mockSystemInfoPort,
            _mockValidator);
    }

    [Fact]
    public void Execute_ShouldThrowArgumentNullException_WhenRequestIsNull()
    {
        Should.Throw<ArgumentNullException>(() => _sut.Execute(null!));
    }

    [Fact]
    public void Execute_ShouldReturnValidationError_WhenValidatorFails()
    {
        var request = new ConfigureAutoLogonRequest(IsDeactivateAction: true);
        _mockValidator.Validate(request).Returns(ValidationResult.Fail("Field invalid"));

        var outcome = _sut.Execute(request);

        (outcome is AutoLogonValidationError).ShouldBeTrue();
    }

    [Fact]
    public void Execute_ShouldReturnDeactivated_WhenDeactivateActionIsTrue()
    {
        var request = new ConfigureAutoLogonRequest(IsDeactivateAction: true);

        var outcome = _sut.Execute(request);

        (outcome is AutoLogonDeactivated).ShouldBeTrue();
        _mockAutoLogonPort.Received(1).DisableAutoLogon();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Execute_ShouldReturnAdminRequiredAndChangeNothing_WhenUserIsNotAdmin(bool isDeactivateAction)
    {
        var request = new ConfigureAutoLogonRequest(IsDeactivateAction: isDeactivateAction, Username: "user", Password: "pass");
        _mockSystemInfoPort.IsUserAdministrator().Returns(false);

        var outcome = _sut.Execute(request);

        (outcome is AutoLogonAdminRequired).ShouldBeTrue();
        _mockAutoLogonPort.ReceivedCalls().ShouldBeEmpty();
        _mockCredentialValidationPort.ReceivedCalls().ShouldBeEmpty();
    }

    [Fact]
    public void Execute_ShouldRestorePasswordlessAndDeactivate_WhenRequested()
    {
        var request = new ConfigureAutoLogonRequest(IsDeactivateAction: true, RestorePasswordlessMode: true);

        var outcome = _sut.Execute(request);

        (outcome is AutoLogonDeactivated).ShouldBeTrue();
        _mockAutoLogonPort.Received(1).SetPasswordlessAuth(true);
        _mockAutoLogonPort.Received(1).DisableAutoLogon();
    }

    [Fact]
    public void Execute_ShouldReturnWindowsHelloBlockActive_WhenWindowsHelloIsActiveAndNotDisabled()
    {
        var request = new ConfigureAutoLogonRequest(
            IsDeactivateAction: false,
            DisablePasswordlessMode: false,
            Username: "user",
            Password: "pass");
        _mockAutoLogonPort.IsPasswordlessAuthEnabled().Returns(true);

        var outcome = _sut.Execute(request);

        (outcome is AutoLogonWindowsHelloBlockActive).ShouldBeTrue();
        _mockCredentialValidationPort.DidNotReceive().ValidateCredentials(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>());
    }

    [Fact]
    public void Execute_ShouldReturnValidationError_WhenCredentialsAreMissing()
    {
        var request = new ConfigureAutoLogonRequest(
            IsDeactivateAction: false,
            Username: "",
            Password: null);

        var outcome = _sut.Execute(request);

        (outcome is AutoLogonValidationError).ShouldBeTrue();
    }

    [Fact]
    public void Execute_ShouldReturnValidationError_WhenCredentialsAreInvalid()
    {
        var request = new ConfigureAutoLogonRequest(
            IsDeactivateAction: false,
            Username: "User",
            Domain: "DOM",
            Password: "WrongPassword");
        _mockAutoLogonPort.IsPasswordlessAuthEnabled().Returns(false);
        _mockCredentialValidationPort.ValidateCredentials("User", "DOM", "WrongPassword").Returns(false);

        var outcome = _sut.Execute(request);

        (outcome is AutoLogonValidationError).ShouldBeTrue();
        _mockAutoLogonPort.DidNotReceive().EnableAutoLogon(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>());
    }

    [Fact]
    public void Execute_ShouldReturnActivated_WhenCredentialsAreValid()
    {
        var request = new ConfigureAutoLogonRequest(
            IsDeactivateAction: false,
            Username: "Admin",
            Domain: "Workgroup",
            Password: "TopSecret");
        _mockAutoLogonPort.IsPasswordlessAuthEnabled().Returns(false);
        _mockCredentialValidationPort.ValidateCredentials("Admin", "Workgroup", "TopSecret").Returns(true);

        var outcome = _sut.Execute(request);

        (outcome is AutoLogonActivated).ShouldBeTrue();
        _mockAutoLogonPort.Received(1).EnableAutoLogon("Admin", "Workgroup", "TopSecret");
    }

    [Fact]
    public void Execute_ShouldReturnDomainError_WhenTheDomainControllerIsUnreachable()
    {
        var request = new ConfigureAutoLogonRequest(
            IsDeactivateAction: false,
            Username: "u",
            Domain: "d",
            Password: "p");
        _mockAutoLogonPort.IsPasswordlessAuthEnabled().Returns(false);
        _mockCredentialValidationPort.ValidateCredentials("u", "d", "p").Returns(_ => throw new DomainControllerUnreachableException());

        var outcome = _sut.Execute(request);

        (outcome is AutoLogonDomainError).ShouldBeTrue();
    }

    [Fact]
    public void Execute_ShouldReturnUnexpectedError_WhenTheSettingsCannotBeWritten()
    {
        var request = new ConfigureAutoLogonRequest(
            IsDeactivateAction: false,
            Username: "u",
            Domain: "d",
            Password: "p");
        _mockAutoLogonPort.IsPasswordlessAuthEnabled().Returns(false);
        _mockCredentialValidationPort.ValidateCredentials("u", "d", "p").Returns(true);
        _mockAutoLogonPort
            .When(x => x.EnableAutoLogon(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>()))
            .Do(_ => throw new InvalidOperationException("Failed to enable AutoLogon."));

        var outcome = _sut.Execute(request);

        (outcome is AutoLogonUnexpectedError).ShouldBeTrue();
    }

    [Fact]
    public void Execute_ShouldReturnUnexpectedError_OnGeneralException()
    {
        var request = new ConfigureAutoLogonRequest(IsDeactivateAction: true);
        _mockAutoLogonPort
            .When(x => x.DisableAutoLogon())
            .Do(_ => throw new InvalidCastException("Critical system error"));

        var outcome = _sut.Execute(request);

        (outcome is AutoLogonUnexpectedError unexpected &&
         unexpected.Message == "An unexpected error occurred during AutoLogon configuration.").ShouldBeTrue();

        _mockLogger.Received(1).LogError(
            LogEventIds.Security.AutoLogonConfigurationFailed,
            Arg.Any<InvalidCastException>(),
            Arg.Any<string>());
    }
}
