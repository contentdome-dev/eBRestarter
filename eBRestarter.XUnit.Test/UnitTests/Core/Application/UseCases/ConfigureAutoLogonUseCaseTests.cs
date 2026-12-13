using System;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Testing;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Shouldly;
using Xunit;
using eBRestarter.Application.AutoLogon.ObjectArchetypes.DTOs;
using eBRestarter.Application.AutoLogon.ObjectArchetypes.Exceptions;
using eBRestarter.Application.AutoLogon.Ports.Outbound;
using eBRestarter.Application.AutoLogon.UseCases;
using eBRestarter.Application.Common.ObjectArchetypes.Constants;
using eBRestarter.Application.Common.ObjectArchetypes.DTOs;
using eBRestarter.Application.Common.Ports.Outbound;
using eBRestarter.Application.SystemInfo.Ports.Outbound;

namespace eBRestarter.XUnit.Test.UnitTests.Core.Application.UseCases;

[Trait("Category", "Unit")]
public class ConfigureAutoLogonUseCaseTests
{
    private readonly IOutboundPortOsAutoLogonRepository _mockAutoLogonPort;
    private readonly IOutboundPortCredentialValidationProvider _mockCredentialValidationPort;
    private readonly FakeLogger<ConfigureAutoLogonUseCase> _mockLogger;
    private readonly IOutboundPortSystemInfoProvider _mockSystemInfoPort;
    private readonly IOutboundPortApplicationValidator<ConfigureAutoLogonRequest> _mockValidator;
    private readonly ConfigureAutoLogonUseCase _sut;

    public ConfigureAutoLogonUseCaseTests()
    {
        _mockAutoLogonPort = Substitute.For<IOutboundPortOsAutoLogonRepository>();
        _mockCredentialValidationPort = Substitute.For<IOutboundPortCredentialValidationProvider>();
        _mockLogger = new FakeLogger<ConfigureAutoLogonUseCase>();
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
        ConfigureAutoLogonRequest request = new(IsDeactivateAction: true);
        _mockValidator.Validate(request).Returns(ValidationResult.Fail("Field invalid"));

        ConfigureAutoLogonResult outcome = _sut.Execute(request);

        (outcome is AutoLogonValidationError).ShouldBeTrue();
    }

    [Fact]
    public void Execute_ShouldReturnDeactivated_WhenDeactivateActionIsTrue()
    {
        ConfigureAutoLogonRequest request = new(IsDeactivateAction: true);

        ConfigureAutoLogonResult outcome = _sut.Execute(request);

        (outcome is AutoLogonDeactivated).ShouldBeTrue();
        _mockAutoLogonPort.Received(1).DisableAutoLogon();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Execute_ShouldReturnAdminRequiredAndChangeNothing_WhenUserIsNotAdmin(bool isDeactivateAction)
    {
        ConfigureAutoLogonRequest request = new(IsDeactivateAction: isDeactivateAction, Username: "user", Password: "pass");
        _mockSystemInfoPort.IsUserAdministrator().Returns(false);

        ConfigureAutoLogonResult outcome = _sut.Execute(request);

        (outcome is AutoLogonAdminRequired).ShouldBeTrue();
        _mockAutoLogonPort.ReceivedCalls().ShouldBeEmpty();
        _mockCredentialValidationPort.ReceivedCalls().ShouldBeEmpty();
    }

    [Fact]
    public void Execute_ShouldRestorePasswordlessAndDeactivate_WhenRequested()
    {
        ConfigureAutoLogonRequest request = new(IsDeactivateAction: true, RestorePasswordlessMode: true);

        ConfigureAutoLogonResult outcome = _sut.Execute(request);

        (outcome is AutoLogonDeactivated).ShouldBeTrue();
        _mockAutoLogonPort.Received(1).SetPasswordlessAuth(true);
        _mockAutoLogonPort.Received(1).DisableAutoLogon();
    }

    [Fact]
    public void Execute_ShouldReturnWindowsHelloBlockActive_WhenWindowsHelloIsActiveAndNotDisabled()
    {
        ConfigureAutoLogonRequest request = new(
            IsDeactivateAction: false,
            DisablePasswordlessMode: false,
            Username: "user",
            Password: "pass");
        _mockAutoLogonPort.IsPasswordlessAuthEnabled().Returns(true);

        ConfigureAutoLogonResult outcome = _sut.Execute(request);

        (outcome is AutoLogonWindowsHelloBlockActive).ShouldBeTrue();
        _mockCredentialValidationPort.DidNotReceive().ValidateCredentials(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>());
    }

    [Fact]
    public void Execute_ShouldReturnValidationError_WhenCredentialsAreMissing()
    {
        ConfigureAutoLogonRequest request = new(
            IsDeactivateAction: false,
            Username: "",
            Password: null);

        ConfigureAutoLogonResult outcome = _sut.Execute(request);

        (outcome is AutoLogonValidationError).ShouldBeTrue();
    }

    [Fact]
    public void Execute_ShouldReturnValidationError_WhenCredentialsAreInvalid()
    {
        ConfigureAutoLogonRequest request = new(
            IsDeactivateAction: false,
            Username: "User",
            Domain: "DOM",
            Password: "WrongPassword");
        _mockAutoLogonPort.IsPasswordlessAuthEnabled().Returns(false);
        _mockCredentialValidationPort.ValidateCredentials("User", "DOM", "WrongPassword").Returns(false);

        ConfigureAutoLogonResult outcome = _sut.Execute(request);

        (outcome is AutoLogonValidationError).ShouldBeTrue();
        _mockAutoLogonPort.DidNotReceive().EnableAutoLogon(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>());
    }

    [Fact]
    public void Execute_ShouldReturnActivated_WhenCredentialsAreValid()
    {
        ConfigureAutoLogonRequest request = new(
            IsDeactivateAction: false,
            Username: "Admin",
            Domain: "Workgroup",
            Password: "TopSecret");
        _mockAutoLogonPort.IsPasswordlessAuthEnabled().Returns(false);
        _mockCredentialValidationPort.ValidateCredentials("Admin", "Workgroup", "TopSecret").Returns(true);

        ConfigureAutoLogonResult outcome = _sut.Execute(request);

        (outcome is AutoLogonActivated).ShouldBeTrue();
        _mockAutoLogonPort.Received(1).EnableAutoLogon("Admin", "Workgroup", "TopSecret");
    }

    [Fact]
    public void Execute_ShouldReturnDomainError_WhenTheDomainControllerIsUnreachable()
    {
        ConfigureAutoLogonRequest request = new(
            IsDeactivateAction: false,
            Username: "u",
            Domain: "d",
            Password: "p");
        _mockAutoLogonPort.IsPasswordlessAuthEnabled().Returns(false);
        _mockCredentialValidationPort.ValidateCredentials("u", "d", "p").Returns(_ => throw new DomainControllerUnreachableException());

        ConfigureAutoLogonResult outcome = _sut.Execute(request);

        (outcome is AutoLogonDomainError).ShouldBeTrue();
    }

    [Fact]
    public void Execute_ShouldReturnUnexpectedError_WhenTheSettingsCannotBeWritten()
    {
        ConfigureAutoLogonRequest request = new(
            IsDeactivateAction: false,
            Username: "u",
            Domain: "d",
            Password: "p");
        _mockAutoLogonPort.IsPasswordlessAuthEnabled().Returns(false);
        _mockCredentialValidationPort.ValidateCredentials("u", "d", "p").Returns(true);
        _mockAutoLogonPort
            .When(x => x.EnableAutoLogon(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>()))
            .Do(_ => throw new InvalidOperationException("Failed to enable AutoLogon."));

        ConfigureAutoLogonResult outcome = _sut.Execute(request);

        (outcome is AutoLogonUnexpectedError).ShouldBeTrue();
    }

    [Fact]
    public void Execute_ShouldReturnUnexpectedError_OnGeneralException()
    {
        ConfigureAutoLogonRequest request = new(IsDeactivateAction: true);
        _mockAutoLogonPort
            .When(x => x.DisableAutoLogon())
            .Do(_ => throw new InvalidCastException("Critical system error"));

        ConfigureAutoLogonResult outcome = _sut.Execute(request);

        (outcome is AutoLogonUnexpectedError unexpected &&
         unexpected.Message == "An unexpected error occurred during AutoLogon configuration.").ShouldBeTrue();

        FakeLogRecord entry = _mockLogger.Collector.GetSnapshot().ShouldHaveSingleItem();
        entry.Level.ShouldBe(LogLevel.Error);
        entry.Id.Id.ShouldBe(LogEventIds.Security.AutoLogonConfigurationFailed);
        entry.Exception.ShouldBeOfType<InvalidCastException>();
    }
}
