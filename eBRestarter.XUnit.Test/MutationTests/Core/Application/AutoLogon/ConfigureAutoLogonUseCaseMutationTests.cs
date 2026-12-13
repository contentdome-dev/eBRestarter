using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Shouldly;
using eBRestarter.Application.AutoLogon.ObjectArchetypes.DTOs;
using eBRestarter.Application.AutoLogon.Ports.Outbound;
using eBRestarter.Application.AutoLogon.UseCases;
using eBRestarter.Application.Common.ObjectArchetypes.DTOs;
using eBRestarter.Application.Common.Ports.Outbound;
using eBRestarter.Application.SystemInfo.Ports.Outbound;

namespace eBRestarter.XUnit.Test.MutationTests.Core.Application.AutoLogon;

/// <summary>
/// The auto-logon repository is a substitute, so nothing is written to the registry.
/// </summary>
[Trait("Category", "Mutation")]
public sealed class ConfigureAutoLogonUseCaseMutationTests
{
    private const string Password = "pass";
    private const string Username = "user";

    private readonly IOutboundPortOsAutoLogonRepository _autoLogon = Substitute.For<IOutboundPortOsAutoLogonRepository>();
    private readonly IOutboundPortCredentialValidationProvider _credentialValidation = Substitute.For<IOutboundPortCredentialValidationProvider>();
    private readonly IOutboundPortSystemInfoProvider _systemInfo = Substitute.For<IOutboundPortSystemInfoProvider>();
    private readonly IOutboundPortApplicationValidator<ConfigureAutoLogonRequest> _validator = Substitute.For<IOutboundPortApplicationValidator<ConfigureAutoLogonRequest>>();
    private readonly ConfigureAutoLogonUseCase _sut;
    private bool _passwordlessEnabled;

    public ConfigureAutoLogonUseCaseMutationTests()
    {
        _autoLogon.IsPasswordlessAuthEnabled().Returns(_ => _passwordlessEnabled);
        _validator.Validate(Arg.Any<ConfigureAutoLogonRequest>()).Returns(ValidationResult.Success());
        _systemInfo.IsUserAdministrator().Returns(true);
        _credentialValidation.ValidateCredentials(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>()).Returns(true);

        _sut = new ConfigureAutoLogonUseCase(
            _autoLogon,
            _credentialValidation,
            NullLogger<ConfigureAutoLogonUseCase>.Instance,
            _systemInfo,
            _validator);
    }

    private static ConfigureAutoLogonRequest Activation(bool disablePasswordless = false, string? username = Username, string? domain = "WORKGROUP", string? password = Password) =>
        new(IsDeactivateAction: false, DisablePasswordlessMode: disablePasswordless, Username: username, Domain: domain, Password: password);

    /// <summary>Windows Hello follows the changes made through the port, unless a test keeps it switched on.</summary>
    private void AllowSwitchingWindowsHello()
    {
        _autoLogon.When(port => port.SetPasswordlessAuth(Arg.Any<bool>())).Do(call => _passwordlessEnabled = call.Arg<bool>());
    }

    [Fact]
    public void Execute_ShouldNotCheckTheCredentials_WhenTheUsernameIsMissing()
    {
        ConfigureAutoLogonResult outcome = _sut.Execute(Activation(username: " "));

        (outcome is AutoLogonValidationError { Message: "Credentials missing." }).ShouldBeTrue();
        _credentialValidation.DidNotReceiveWithAnyArgs().ValidateCredentials(default!, default!, default!);
        _autoLogon.DidNotReceiveWithAnyArgs().EnableAutoLogon(default!, default!, default!);
    }

    [Fact]
    public void Execute_ShouldUseAnEmptyDomain_WhenNoDomainIsGiven()
    {
        ConfigureAutoLogonResult outcome = _sut.Execute(Activation(domain: null));

        (outcome is AutoLogonActivated).ShouldBeTrue();
        _credentialValidation.Received(1).ValidateCredentials(Username, string.Empty, Password);
        _autoLogon.Received(1).EnableAutoLogon(Username, string.Empty, Password);
    }

    [Fact]
    public void Execute_ShouldDisableWindowsHelloAndActivate_WhenRequested()
    {
        _passwordlessEnabled = true;
        AllowSwitchingWindowsHello();

        ConfigureAutoLogonResult outcome = _sut.Execute(Activation(disablePasswordless: true));

        (outcome is AutoLogonActivated).ShouldBeTrue();
        Received.InOrder(() =>
        {
            _autoLogon.SetPasswordlessAuth(false);
            _autoLogon.EnableAutoLogon(Username, "WORKGROUP", Password);
        });
        _autoLogon.DidNotReceive().SetPasswordlessAuth(true);
    }

    [Fact]
    public void Execute_ShouldRestoreWindowsHello_WhenItStaysActiveAfterDisablingIt()
    {
        _passwordlessEnabled = true;

        ConfigureAutoLogonResult outcome = _sut.Execute(Activation(disablePasswordless: true));

        (outcome is AutoLogonWindowsHelloBlockActive).ShouldBeTrue();
        Received.InOrder(() =>
        {
            _autoLogon.SetPasswordlessAuth(false);
            _autoLogon.SetPasswordlessAuth(true);
        });
        _autoLogon.DidNotReceiveWithAnyArgs().EnableAutoLogon(default!, default!, default!);
    }

    [Fact]
    public void Execute_ShouldRestoreWindowsHello_WhenActivatingFailsAfterDisablingIt()
    {
        _passwordlessEnabled = true;
        AllowSwitchingWindowsHello();
        _autoLogon.When(port => port.EnableAutoLogon(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>())).Throw(new UnauthorizedAccessException("Access denied."));

        ConfigureAutoLogonResult outcome = _sut.Execute(Activation(disablePasswordless: true));

        (outcome is AutoLogonUnexpectedError).ShouldBeTrue();
        Received.InOrder(() =>
        {
            _autoLogon.SetPasswordlessAuth(false);
            _autoLogon.EnableAutoLogon(Username, "WORKGROUP", Password);
            _autoLogon.SetPasswordlessAuth(true);
        });
    }

    [Fact]
    public void Execute_ShouldReturnTheFailure_WhenTheRollbackFailsToo()
    {
        AllowSwitchingWindowsHello();
        _autoLogon.When(port => port.SetPasswordlessAuth(true)).Throw(new UnauthorizedAccessException("Access denied."));
        _autoLogon.When(port => port.EnableAutoLogon(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>())).Throw(new InvalidOperationException("Failed to enable AutoLogon."));

        ConfigureAutoLogonResult outcome = _sut.Execute(Activation(disablePasswordless: true));

        (outcome is AutoLogonUnexpectedError).ShouldBeTrue();
        _autoLogon.Received(1).SetPasswordlessAuth(true);
    }

    [Fact]
    public void Execute_ShouldNotTouchWindowsHello_WhenActivatingFailsWithoutDisablingIt()
    {
        _autoLogon.When(port => port.EnableAutoLogon(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>())).Throw(new UnauthorizedAccessException("Access denied."));

        ConfigureAutoLogonResult outcome = _sut.Execute(Activation(disablePasswordless: false));

        (outcome is AutoLogonUnexpectedError).ShouldBeTrue();
        _autoLogon.DidNotReceiveWithAnyArgs().SetPasswordlessAuth(default);
    }

    [Fact]
    public void Execute_ShouldNotTouchWindowsHello_WhenItWasSwitchedOnByOthersDuringTheActivation()
    {
        _autoLogon.IsPasswordlessAuthEnabled().Returns(false, true);

        ConfigureAutoLogonResult outcome = _sut.Execute(Activation(disablePasswordless: false));

        (outcome is AutoLogonWindowsHelloBlockActive).ShouldBeTrue();
        _autoLogon.DidNotReceiveWithAnyArgs().SetPasswordlessAuth(default);
        _autoLogon.DidNotReceiveWithAnyArgs().EnableAutoLogon(default!, default!, default!);
    }
}
