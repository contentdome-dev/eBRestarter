using eBRestarter.Application.AutoLogon.Ports.Outbound;
using eBRestarter.Application.Common.BehavioralComponents.Extensions;
using eBRestarter.Application.Common.ObjectArchetypes.Constants;
using eBRestarter.Infrastructure.AutoLogon.BehavioralComponents.Wrappers.Interfaces;
using Microsoft.Extensions.Logging;
using System.Runtime.Versioning;

namespace eBRestarter.Infrastructure.AutoLogon.Adapters.Outbound;

[SupportedOSPlatform("windows")]
public sealed partial class AdapterWindowsAutoLogonRepository : IOutboundPortOsAutoLogonRepository
{
    private const string ActiveStateText = "Active";
    private const string AutoAdminLogonDisabledValue = "0";
    private const string AutoAdminLogonEnabledValue = "1";
    private const string AutoAdminLogonKey = "AutoAdminLogon";
    private const string AutoLogonDisabledLogMessage = "AutoLogon disabled.";
    private const string AutoLogonEnabledLogMessage = "AutoLogon successfully enabled for user '{User}'.";
    private const string DefaultDomainNameKey = "DefaultDomainName";
    private const string DefaultPasswordKey = "DefaultPassword";
    private const string DefaultUserNameKey = "DefaultUserName";
    private const string DevicePasswordLessBuildVersionKey = "DevicePasswordLessBuildVersion";
    private const string DisableAutoLogonFailedExceptionMessage = "Failed to disable AutoLogon.";
    private const string EnableAutoLogonFailedExceptionMessage = "Failed to enable AutoLogon.";
    private const string ErrorReadingPasswordLessRegistryKeyLogMessage = "Error while reading the PasswordLess registry key.";
    private const string InactiveStateText = "Inactive";
    private const int PasswordLessActiveValue = 2;
    private const int PasswordLessInactiveValue = 0;
    private const string PasswordLessKeyNotFoundWarningLogMessage = "Registry key for PasswordLess Device not found. Skipping recreation since this is system-specific.";
    private const string PasswordLessModeChangedLogMessage = "Windows Hello Passwordless Mode changed to {State} ({Value}).";
    private const string PasswordLessPermissionExceptionMessage = "Insufficient permissions to modify the PasswordLess registry key. The application must be run as Administrator.";
    private const string PasswordLessUnexpectedExceptionMessage = "An unexpected error occurred while writing the PasswordLess registry key.";
    private const string RollbackFailedLogMessage = "Switching the automatic sign-in off again after a failed activation failed.";

    private readonly ILogger<AdapterWindowsAutoLogonRepository> _logger;
    private readonly IWindowsLogonSettingsWrapper _logonSettings;


    public AdapterWindowsAutoLogonRepository(ILogger<AdapterWindowsAutoLogonRepository> logger, IWindowsLogonSettingsWrapper logonSettings)
    {
        _logger = logger;

        _logonSettings = logonSettings;
    }


    public void DisableAutoLogon()
    {
        try
        {
            _logonSettings.SetWinlogonValue(AutoAdminLogonKey, AutoAdminLogonDisabledValue);

            // Other tools write the password in plain text, readable by every local user; it goes as well.
            _logonSettings.DeleteWinlogonValue(DefaultPasswordKey);

            _logonSettings.StoreLsaSecret(DefaultPasswordKey, null);

            LogAutoLogonDisabled();
        }
        catch (Exception ex)
        {
            throw new InvalidOperationException(DisableAutoLogonFailedExceptionMessage, ex);
        }
    }

    public void EnableAutoLogon(string username, string domain, string password)
    {
        ArgumentNullException.ThrowIfNull(username);
        ArgumentNullException.ThrowIfNull(password);

        // The password comes first and the switch last: if a step fails, Windows must not try an automatic sign-in
        // without a valid password at the next start.
        bool secretStored = false;

        try
        {
            _logonSettings.StoreLsaSecret(DefaultPasswordKey, password);

            secretStored = true;

            // The password is only kept as LSA secret; a plain text value in the registry is removed.
            _logonSettings.DeleteWinlogonValue(DefaultPasswordKey);

            _logonSettings.SetWinlogonValue(DefaultUserNameKey, username);

            if (string.IsNullOrWhiteSpace(domain))
            {
                _logonSettings.DeleteWinlogonValue(DefaultDomainNameKey);
            }
            else
            {
                _logonSettings.SetWinlogonValue(DefaultDomainNameKey, domain);
            }

            _logonSettings.SetWinlogonValue(AutoAdminLogonKey, AutoAdminLogonEnabledValue);

            if (_logger.IsEnabled(LogLevel.Information))
            {
                string maskedUsername = LogRedaction.MaskIdentifier(username);

                LogAutoLogonEnabled(maskedUsername);
            }
        }
        catch (Exception ex)
        {
            RollBackActivation(secretStored);

            throw new InvalidOperationException(EnableAutoLogonFailedExceptionMessage, ex);
        }
    }

    // Leaves the automatic sign-in off; each step on its own, so one failure does not stop the others.
    private void RollBackActivation(bool secretStored)
    {
        try
        {
            _logonSettings.SetWinlogonValue(AutoAdminLogonKey, AutoAdminLogonDisabledValue);
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            LogRollbackFailed(exception);
        }

        if (!secretStored)
        {
            return;
        }

        try
        {
            _logonSettings.StoreLsaSecret(DefaultPasswordKey, null);
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            LogRollbackFailed(exception);
        }
    }

    public bool IsAutoLogonEnabled()
    {
        string? val = _logonSettings.GetWinlogonValue(AutoAdminLogonKey) as string;

        return val == AutoAdminLogonEnabledValue;
    }

    public bool IsPasswordlessAuthEnabled()
    {
        try
        {
            if (_logonSettings.GetPasswordLessValue(DevicePasswordLessBuildVersionKey) is PasswordLessActiveValue)
            {
                return true;
            }
        }
        catch (Exception ex)
        {
            LogPasswordlessReadFailed(ex);
        }

        return false;
    }

    public void SetPasswordlessAuth(bool enable)
    {
        try
        {
            int valueToSet = enable ? PasswordLessActiveValue : PasswordLessInactiveValue;

            if (!_logonSettings.TrySetPasswordLessValue(DevicePasswordLessBuildVersionKey, valueToSet))
            {
                LogPasswordlessRegistryKeyMissing();
            }
            else if (_logger.IsEnabled(LogLevel.Information))
            {
                LogPasswordlessModeChanged(enable ? ActiveStateText : InactiveStateText, valueToSet);
            }
        }
        catch (UnauthorizedAccessException ex)
        {
            throw new UnauthorizedAccessException(PasswordLessPermissionExceptionMessage, ex);
        }
        catch (Exception ex)
        {
            throw new InvalidOperationException(PasswordLessUnexpectedExceptionMessage, ex);
        }
    }

    [LoggerMessage(EventId = LogEventIds.Security.AutoLogonDisabled, Level = LogLevel.Information, Message = AutoLogonDisabledLogMessage)]
    private partial void LogAutoLogonDisabled();

    [LoggerMessage(EventId = LogEventIds.Security.AutoLogonEnabled, Level = LogLevel.Information, Message = AutoLogonEnabledLogMessage, SkipEnabledCheck = true)]
    private partial void LogAutoLogonEnabled(string user);

    [LoggerMessage(EventId = LogEventIds.Security.AutoLogonConfigurationFailed, Level = LogLevel.Error, Message = RollbackFailedLogMessage)]
    private partial void LogRollbackFailed(Exception exception);

    [LoggerMessage(EventId = LogEventIds.Security.PasswordlessReadFailed, Level = LogLevel.Error, Message = ErrorReadingPasswordLessRegistryKeyLogMessage)]
    private partial void LogPasswordlessReadFailed(Exception exception);

    [LoggerMessage(EventId = LogEventIds.Security.PasswordlessRegistryKeyMissing, Level = LogLevel.Warning, Message = PasswordLessKeyNotFoundWarningLogMessage)]
    private partial void LogPasswordlessRegistryKeyMissing();

    [LoggerMessage(EventId = LogEventIds.Security.PasswordlessModeChanged, Level = LogLevel.Information, Message = PasswordLessModeChangedLogMessage, SkipEnabledCheck = true)]
    private partial void LogPasswordlessModeChanged(string state, int value);
}
