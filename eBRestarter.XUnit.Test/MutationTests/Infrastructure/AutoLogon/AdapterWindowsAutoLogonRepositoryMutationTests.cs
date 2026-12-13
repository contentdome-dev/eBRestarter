using System.ComponentModel;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Testing;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Shouldly;
using eBRestarter.Application.Common.ObjectArchetypes.Constants;
using eBRestarter.Infrastructure.AutoLogon.Adapters.Outbound;
using eBRestarter.Infrastructure.AutoLogon.BehavioralComponents.Wrappers.Interfaces;

namespace eBRestarter.XUnit.Test.MutationTests.Infrastructure.AutoLogon;

/// <summary>
/// The Windows settings are a substitute, so nothing is written to the registry or to the LSA secrets.
/// </summary>
[Trait("Category", "Mutation")]
public sealed class AdapterWindowsAutoLogonRepositoryMutationTests
{
    private const string Username = "SurfUser";
    private const string Password = "secret-password";

    private readonly FakeLogger<AdapterWindowsAutoLogonRepository> _logger = new();
    private readonly IWindowsLogonSettingsWrapper _settings = Substitute.For<IWindowsLogonSettingsWrapper>();
    private readonly AdapterWindowsAutoLogonRepository _sut;

    public AdapterWindowsAutoLogonRepositoryMutationTests()
    {
        _sut = new AdapterWindowsAutoLogonRepository(_logger, _settings);
    }

    [Fact]
    public void EnableAutoLogon_ShouldWriteTheLogonValues_AndKeepThePasswordOnlyAsLsaSecret()
    {
        _sut.EnableAutoLogon(Username, "WORKGROUP", Password);

        Received.InOrder(() =>
        {
            _settings.StoreLsaSecret("DefaultPassword", Password);
            _settings.DeleteWinlogonValue("DefaultPassword");
            _settings.SetWinlogonValue("DefaultUserName", Username);
            _settings.SetWinlogonValue("DefaultDomainName", "WORKGROUP");
            _settings.SetWinlogonValue("AutoAdminLogon", "1");
        });
        _settings.DidNotReceive().SetWinlogonValue("DefaultPassword", Arg.Any<string>());
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void EnableAutoLogon_ShouldRemoveTheDomain_WhenItIsALocalAccount(string domain)
    {
        _sut.EnableAutoLogon(Username, domain, Password);

        _settings.Received(1).DeleteWinlogonValue("DefaultDomainName");
        _settings.DidNotReceive().SetWinlogonValue("DefaultDomainName", Arg.Any<string>());
    }

    [Fact]
    public void EnableAutoLogon_ShouldThrowArgumentNullException_WithoutWriting_WhenTheUsernameIsMissing()
    {
        Should.Throw<ArgumentNullException>(() => _sut.EnableAutoLogon(null!, "WORKGROUP", Password));

        _settings.ReceivedCalls().ShouldBeEmpty();
    }

    [Fact]
    public void EnableAutoLogon_ShouldThrowArgumentNullException_WithoutWriting_WhenThePasswordIsMissing()
    {
        Should.Throw<ArgumentNullException>(() => _sut.EnableAutoLogon(Username, "WORKGROUP", null!));

        _settings.ReceivedCalls().ShouldBeEmpty();
    }

    [Fact]
    public void EnableAutoLogon_ShouldReportAWindowsError_AsFailedToEnable()
    {
        Win32Exception windowsError = new(5, "Access denied");
        _settings.When(settings => settings.StoreLsaSecret(Arg.Any<string>(), Arg.Any<string?>())).Throw(windowsError);

        InvalidOperationException exception = Should.Throw<InvalidOperationException>(() => _sut.EnableAutoLogon(Username, "WORKGROUP", Password));

        exception.Message.ShouldBe("Failed to enable AutoLogon.");
        exception.InnerException.ShouldBeSameAs(windowsError);
    }

    [Fact]
    public void EnableAutoLogon_ShouldLeaveTheSignInOffAndRemoveTheSecret_WhenAStepAfterThePasswordFails()
    {
        InvalidOperationException missingKey = new("Winlogon Registry Key not found.");
        _settings.When(settings => settings.SetWinlogonValue("DefaultUserName", Arg.Any<string>())).Throw(missingKey);

        InvalidOperationException exception = Should.Throw<InvalidOperationException>(() => _sut.EnableAutoLogon(Username, "WORKGROUP", Password));

        exception.Message.ShouldBe("Failed to enable AutoLogon.");
        exception.InnerException.ShouldBeSameAs(missingKey);
        _settings.DidNotReceive().SetWinlogonValue("AutoAdminLogon", "1");
        Received.InOrder(() =>
        {
            _settings.StoreLsaSecret("DefaultPassword", Password);
            _settings.SetWinlogonValue("AutoAdminLogon", "0");
            _settings.StoreLsaSecret("DefaultPassword", null);
        });
    }

    [Fact]
    public void EnableAutoLogon_ShouldChangeNothingElse_WhenThePasswordCannotBeStored()
    {
        Win32Exception lsaFailure = new(5);
        _settings.When(settings => settings.StoreLsaSecret("DefaultPassword", Password)).Throw(lsaFailure);

        InvalidOperationException exception = Should.Throw<InvalidOperationException>(() => _sut.EnableAutoLogon(Username, "WORKGROUP", Password));

        exception.InnerException.ShouldBeSameAs(lsaFailure);
        _settings.DidNotReceive().SetWinlogonValue("AutoAdminLogon", "1");
        _settings.DidNotReceive().SetWinlogonValue("DefaultUserName", Arg.Any<string>());
        _settings.Received(1).SetWinlogonValue("AutoAdminLogon", "0");
        _settings.DidNotReceive().StoreLsaSecret("DefaultPassword", null);
    }

    [Fact]
    public void EnableAutoLogon_ShouldStillReportTheFailure_WhenTheRollbackFailsToo()
    {
        InvalidOperationException missingKey = new("Winlogon Registry Key not found.");
        _settings.When(settings => settings.SetWinlogonValue(Arg.Any<string>(), Arg.Any<string>())).Throw(missingKey);
        _settings.When(settings => settings.StoreLsaSecret("DefaultPassword", null)).Throw(new System.ComponentModel.Win32Exception(5));

        InvalidOperationException exception = Should.Throw<InvalidOperationException>(() => _sut.EnableAutoLogon(Username, "WORKGROUP", Password));

        exception.InnerException.ShouldBeSameAs(missingKey);
        _logger.Collector.GetSnapshot().Count(entry => entry.Id.Id == LogEventIds.Security.AutoLogonConfigurationFailed).ShouldBe(2);
    }

    [Fact]
    public void EnableAutoLogon_ShouldLogTheChange_WithoutTheUsername()
    {
        _sut.EnableAutoLogon(Username, "WORKGROUP", Password);

        FakeLogRecord entry = _logger.Collector.GetSnapshot().ShouldHaveSingleItem();
        entry.Id.Id.ShouldBe(LogEventIds.Security.AutoLogonEnabled);
        entry.Message.ShouldNotContain(Username);
        entry.Message.ShouldNotContain(Password);
    }

    [Fact]
    public void DisableAutoLogon_ShouldSwitchTheLogonOff_AndDeleteTheLsaSecret()
    {
        _sut.DisableAutoLogon();

        Received.InOrder(() =>
        {
            _settings.SetWinlogonValue("AutoAdminLogon", "0");
            _settings.DeleteWinlogonValue("DefaultPassword");
            _settings.StoreLsaSecret("DefaultPassword", null);
        });
    }

    [Fact]
    public void DisableAutoLogon_ShouldReportEveryError_AsFailedToDisable()
    {
        InvalidOperationException missingKey = new("Winlogon Registry Key not found.");
        _settings.When(settings => settings.SetWinlogonValue(Arg.Any<string>(), Arg.Any<string>())).Throw(missingKey);

        InvalidOperationException exception = Should.Throw<InvalidOperationException>(() => _sut.DisableAutoLogon());

        exception.Message.ShouldBe("Failed to disable AutoLogon.");
        exception.InnerException.ShouldBeSameAs(missingKey);
        _settings.DidNotReceiveWithAnyArgs().StoreLsaSecret(default!, default);
    }

    public static TheoryData<object?, bool> AutoAdminLogonValues => new()
    {
        { "1", true },
        { "0", false },
        { null, false },
        { 1, false },
    };

    [Theory]
    [MemberData(nameof(AutoAdminLogonValues))]
    public void IsAutoLogonEnabled_ShouldBeTrue_OnlyForTheStringOne(object? value, bool expected)
    {
        _settings.GetWinlogonValue("AutoAdminLogon").Returns(value);

        _sut.IsAutoLogonEnabled().ShouldBe(expected);
    }

    public static TheoryData<object?, bool> PasswordLessValues => new()
    {
        { 2, true },
        { 0, false },
        { null, false },
        { "2", false },
    };

    [Theory]
    [MemberData(nameof(PasswordLessValues))]
    public void IsPasswordlessAuthEnabled_ShouldBeTrue_OnlyForTheNumberTwo(object? value, bool expected)
    {
        _settings.GetPasswordLessValue("DevicePasswordLessBuildVersion").Returns(value);

        _sut.IsPasswordlessAuthEnabled().ShouldBe(expected);
    }

    [Fact]
    public void IsPasswordlessAuthEnabled_ShouldBeFalse_WhenTheValueCannotBeRead()
    {
        _settings.GetPasswordLessValue(Arg.Any<string>()).Throws(new UnauthorizedAccessException());

        _sut.IsPasswordlessAuthEnabled().ShouldBeFalse();
    }

    [Theory]
    [InlineData(true, 2)]
    [InlineData(false, 0)]
    public void SetPasswordlessAuth_ShouldWriteTheValueOfTheMode(bool enable, int expectedValue)
    {
        _settings.TrySetPasswordLessValue(Arg.Any<string>(), Arg.Any<int>()).Returns(true);

        _sut.SetPasswordlessAuth(enable);

        _settings.Received(1).TrySetPasswordLessValue("DevicePasswordLessBuildVersion", expectedValue);
        _logger.Collector.GetSnapshot().ShouldNotContain(entry => entry.Id.Id == LogEventIds.Security.PasswordlessRegistryKeyMissing);
    }

    [Fact]
    public void SetPasswordlessAuth_ShouldOnlyWarn_WhenTheKeyDoesNotExist()
    {
        _settings.TrySetPasswordLessValue(Arg.Any<string>(), Arg.Any<int>()).Returns(false);

        Should.NotThrow(() => _sut.SetPasswordlessAuth(true));

        _logger.Collector.GetSnapshot().ShouldContain(entry =>
            entry.Id.Id == LogEventIds.Security.PasswordlessRegistryKeyMissing && entry.Level == LogLevel.Warning);
    }

    [Fact]
    public void SetPasswordlessAuth_ShouldReportMissingRights_AsUnauthorizedAccess()
    {
        UnauthorizedAccessException denied = new("denied");
        _settings.TrySetPasswordLessValue(Arg.Any<string>(), Arg.Any<int>()).Throws(denied);

        UnauthorizedAccessException exception = Should.Throw<UnauthorizedAccessException>(() => _sut.SetPasswordlessAuth(true));

        exception.ShouldNotBeSameAs(denied);
        exception.InnerException.ShouldBeSameAs(denied);
    }

    [Fact]
    public void SetPasswordlessAuth_ShouldReportOtherErrors_AsInvalidOperation()
    {
        IOException failure = new("broken");
        _settings.TrySetPasswordLessValue(Arg.Any<string>(), Arg.Any<int>()).Throws(failure);

        InvalidOperationException exception = Should.Throw<InvalidOperationException>(() => _sut.SetPasswordlessAuth(false));

        exception.InnerException.ShouldBeSameAs(failure);
    }
}
