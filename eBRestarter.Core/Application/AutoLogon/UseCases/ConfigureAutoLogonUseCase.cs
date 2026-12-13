using Microsoft.Extensions.Logging;
using eBRestarter.Application.AutoLogon.BehavioralComponents.Extensions;
using eBRestarter.Application.AutoLogon.ObjectArchetypes.DTOs;
using eBRestarter.Application.AutoLogon.ObjectArchetypes.Exceptions;
using eBRestarter.Application.AutoLogon.Ports.Outbound;
using eBRestarter.Application.Common.ObjectArchetypes.DTOs;
using eBRestarter.Application.Common.Ports.Outbound;
using eBRestarter.Application.SystemInfo.Ports.Outbound;

namespace eBRestarter.Application.AutoLogon.UseCases;

public sealed class ConfigureAutoLogonUseCase
{
    private const string ErrorMessageAdminRequired = "Administrator rights required to change AutoLogon.";
    private const string ErrorMessageCredentialsMissing = "Credentials missing.";
    private const string ErrorMessageDomainError = "Domain error.";
    private const string ErrorMessageInvalidCredentials = "Invalid credentials.";
    private const string ErrorMessageUnexpected = "An unexpected error occurred during AutoLogon configuration.";
    private const string ErrorMessageValidationFailed = "Validation failed.";

    private readonly IOutboundPortOsAutoLogonRepository _autoLogonPort;
    private readonly IOutboundPortCredentialValidationProvider _credentialValidationPort;
    private readonly ILogger<ConfigureAutoLogonUseCase> _logger;
    private readonly IOutboundPortSystemInfoProvider _systemInfoPort;
    private readonly IOutboundPortApplicationValidator<ConfigureAutoLogonRequest> _validator;

    public ConfigureAutoLogonUseCase(
        IOutboundPortOsAutoLogonRepository autoLogonPort,
        IOutboundPortCredentialValidationProvider credentialValidationPort,
        ILogger<ConfigureAutoLogonUseCase> logger,
        IOutboundPortSystemInfoProvider systemInfoPort,
        IOutboundPortApplicationValidator<ConfigureAutoLogonRequest> validator)
    {
        _autoLogonPort = autoLogonPort;
        _credentialValidationPort = credentialValidationPort;
        _logger = logger;
        _systemInfoPort = systemInfoPort;
        _validator = validator;
    }

    /// <summary>
    /// Data the auto-logon dialog needs before the user enters anything.
    /// </summary>
    public AutoLogonPreconditions RetrievePreconditions()
    {
        return new(
            CurrentUser: _systemInfoPort.RetrieveCurrentUserName(),
            CurrentDomain: _systemInfoPort.RetrieveCurrentDomainName(),
            IsPasswordlessAuthEnabled: _autoLogonPort.IsPasswordlessAuthEnabled(),
            IsAdministrator: _systemInfoPort.IsUserAdministrator());
    }

    public ConfigureAutoLogonResult Execute(ConfigureAutoLogonRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        ValidationResult validationResult = _validator.Validate(request);

        if (validationResult.IsValid is false)
        {
            return new AutoLogonValidationError(ErrorMessageValidationFailed);
        }

        try
        {
            // Both actions write to HKEY_LOCAL_MACHINE.
            if (_systemInfoPort.IsUserAdministrator() is false)
            {
                return new AutoLogonAdminRequired(ErrorMessageAdminRequired);
            }

            if (request.IsDeactivateAction)
            {
                return HandleDeactivation(request);
            }

            return HandleActivation(request);
        }
        catch (DomainControllerUnreachableException exception)
        {
            _logger.LogDomainControllerUnreachable(exception);

            return new AutoLogonDomainError(ErrorMessageDomainError);
        }
        catch (Exception exception)
        {
            _logger.LogConfigurationUnexpectedError(exception);

            return new AutoLogonUnexpectedError(ErrorMessageUnexpected);
        }
    }

    private ConfigureAutoLogonResult HandleDeactivation(ConfigureAutoLogonRequest request)
    {
        if (request.RestorePasswordlessMode)
        {
            _autoLogonPort.SetPasswordlessAuth(true);
        }

        _autoLogonPort.DisableAutoLogon();

        return new AutoLogonDeactivated();
    }

    private ConfigureAutoLogonResult HandleActivation(ConfigureAutoLogonRequest request)
    {
        if (request.DisablePasswordlessMode is false && _autoLogonPort.IsPasswordlessAuthEnabled())
        {
            return new AutoLogonWindowsHelloBlockActive();
        }


        if (string.IsNullOrWhiteSpace(request.Username) || request.Password is null)
        {
            return new AutoLogonValidationError(ErrorMessageCredentialsMissing);
        }


        string domain = request.Domain ?? string.Empty;

        if (_credentialValidationPort.ValidateCredentials(request.Username, domain, request.Password) is false)
        {
            return new AutoLogonValidationError(ErrorMessageInvalidCredentials);
        }


        return ApplyAutoLogonActivation(request, domain);
    }

    private ConfigureAutoLogonResult ApplyAutoLogonActivation(ConfigureAutoLogonRequest request, string domain)
    {
        bool passwordlessWasDisabledByUs = false;

        try
        {
            if (request.DisablePasswordlessMode)
            {
                _autoLogonPort.SetPasswordlessAuth(false);

                passwordlessWasDisabledByUs = true;
            }

            if (_autoLogonPort.IsPasswordlessAuthEnabled())
            {
                RestorePasswordlessMode(passwordlessWasDisabledByUs);

                return new AutoLogonWindowsHelloBlockActive();
            }

            _autoLogonPort.EnableAutoLogon(request.Username!, domain, request.Password!);

            return new AutoLogonActivated();
        }
        catch
        {
            RestorePasswordlessMode(passwordlessWasDisabledByUs);

            throw;
        }
    }

    private void RestorePasswordlessMode(bool passwordlessWasDisabledByUs)
    {
        if (passwordlessWasDisabledByUs is false)
        {
            return;
        }


        try
        {
            _autoLogonPort.SetPasswordlessAuth(true);
        }
        catch (Exception rollbackException)
        {
            _logger.LogPasswordlessRollbackFailed(rollbackException);
        }
    }
}
