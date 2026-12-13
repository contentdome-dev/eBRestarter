using eBRestarter.Application.Common.ObjectArchetypes.Constants;
using Microsoft.Extensions.Logging;

namespace eBRestarter.Presentation.BehavioralComponents.Extensions;

internal static partial class DialogViewModelLogExtensions
{
    [LoggerMessage(
        EventId = LogEventIds.Configuration.ApiKeyEncryptionFailed,
        Level = LogLevel.Error,
        Message = "Saving the API credentials failed; the configuration was not written.")]
    internal static partial void LogApiCredentialsSaveFailed(this ILogger logger, Exception exception);

    [LoggerMessage(
        EventId = LogEventIds.Browser.BrowserCacheFileDeletionFailed,
        Level = LogLevel.Error,
        Message = "Browser cleanup failed unexpectedly.")]
    internal static partial void LogBrowserCleanupFailed(this ILogger logger, Exception exception);

    [LoggerMessage(
        EventId = LogEventIds.Browser.BrowserProfileDiscoveryFailed,
        Level = LogLevel.Error,
        Message = "Refreshing the add-on status of one browser failed.")]
    internal static partial void LogAddonStatusRefreshFailed(this ILogger logger, Exception exception);
}
