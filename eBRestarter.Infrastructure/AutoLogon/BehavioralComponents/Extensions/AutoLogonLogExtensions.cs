using Microsoft.Extensions.Logging;
using eBRestarter.Application.AutoLogon.ObjectArchetypes.Enums;
using eBRestarter.Application.Common.ObjectArchetypes.Constants;

namespace eBRestarter.Infrastructure.AutoLogon.BehavioralComponents.Extensions;

internal static partial class AutoLogonLogExtensions
{
    [LoggerMessage(
        EventId = LogEventIds.Security.AutoLogonDisabled,
        Level = LogLevel.Information,
        Message = "AutoLogon disabled.")]
    internal static partial void LogAutoLogonDisabled(this ILogger logger);

    [LoggerMessage(
        EventId = LogEventIds.Security.AutoLogonEnabled,
        Level = LogLevel.Information,
        Message = "AutoLogon successfully enabled for user '{User}'.",
        SkipEnabledCheck = true)]
    internal static partial void LogAutoLogonEnabled(this ILogger logger, string user);

    [LoggerMessage(
        EventId = LogEventIds.Security.AutoLogonConfigurationFailed,
        Level = LogLevel.Error,
        Message = "Switching the automatic sign-in off again after a failed activation failed.")]
    internal static partial void LogRollbackFailed(this ILogger logger, Exception exception);

    [LoggerMessage(
        EventId = LogEventIds.Security.PasswordlessReadFailed,
        Level = LogLevel.Error,
        Message = "Error while reading the PasswordLess registry key.")]
    internal static partial void LogPasswordlessReadFailed(this ILogger logger, Exception exception);

    [LoggerMessage(
        EventId = LogEventIds.Security.PasswordlessRegistryKeyMissing,
        Level = LogLevel.Warning,
        Message = "Registry key for PasswordLess Device not found. Skipping recreation since this is system-specific.")]
    internal static partial void LogPasswordlessRegistryKeyMissing(this ILogger logger);

    [LoggerMessage(
        EventId = LogEventIds.Security.PasswordlessModeChanged,
        Level = LogLevel.Information,
        Message = "Windows Hello Passwordless Mode changed to {State} ({Value}).")]
    internal static partial void LogPasswordlessModeChanged(this ILogger logger, string state, int value);

    [LoggerMessage(
        EventId = LogEventIds.Security.CredentialValidationRejected,
        Level = LogLevel.Warning,
        Message = "Credential validation REJECTED for user {User} in scope {Scope}.")]
    internal static partial void LogCredentialValidationRejected(this ILogger logger, string user, DirectoryContextScope scope);

    [LoggerMessage(
        EventId = LogEventIds.Security.CredentialValidationErrored,
        Level = LogLevel.Warning,
        Message = "Credential validation for user {User} in scope {Scope} failed with an unexpected error; treating the credentials as invalid.")]
    internal static partial void LogCredentialValidationError(this ILogger logger, Exception exception, string user, DirectoryContextScope scope);
}
