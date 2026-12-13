using Microsoft.Extensions.Logging;
using eBRestarter.Application.Browsers.ObjectArchetypes.Enums;
using eBRestarter.Application.Common.ObjectArchetypes.Constants;

namespace eBRestarter.Application.Cleanup.BehavioralComponents.Extensions;

internal static partial class CleanupLogExtensions
{
    [LoggerMessage(
        EventId = LogEventIds.Browser.BrowserCleanupRequestRejected,
        Level = LogLevel.Warning,
        Message = "Browser cleanup request rejected: {Reason}")]
    internal static partial void LogCleanupRequestRejected(this ILogger logger, string reason);

    [LoggerMessage(
        EventId = LogEventIds.Browser.BrowserCleanupFailed,
        Level = LogLevel.Error,
        Message = "Unexpected error deleting browser content for browser {BrowserType}.")]
    internal static partial void LogUnexpectedCleanupError(this ILogger logger, Exception exception, BrowserType browserType);
}
