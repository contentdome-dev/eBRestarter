using Microsoft.Extensions.Logging;
using eBRestarter.Application.Common.ObjectArchetypes.Constants;

namespace eBRestarter.Application.AutoLogon.BehavioralComponents.Extensions;

internal static partial class AutoLogonLogExtensions
{
    [LoggerMessage(
        EventId = LogEventIds.Security.AutoLogonDomainControllerUnreachable,
        Level = LogLevel.Error,
        Message = "AutoLogon configuration failed while reaching the domain controller.")]
    internal static partial void LogDomainControllerUnreachable(this ILogger logger, Exception exception);

    [LoggerMessage(
        EventId = LogEventIds.Security.AutoLogonConfigurationFailed,
        Level = LogLevel.Error,
        Message = "AutoLogon configuration failed with an unexpected error.")]
    internal static partial void LogConfigurationUnexpectedError(this ILogger logger, Exception exception);

    [LoggerMessage(
        EventId = LogEventIds.Security.PasswordlessRollbackFailed,
        Level = LogLevel.Error,
        Message = "AutoLogon rollback failed; passwordless sign-in remains disabled on this machine.")]
    internal static partial void LogPasswordlessRollbackFailed(this ILogger logger, Exception exception);
}
