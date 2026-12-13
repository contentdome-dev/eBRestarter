using Microsoft.Extensions.Logging;
using eBRestarter.Application.Common.ObjectArchetypes.Constants;

namespace eBRestarter.Application.Browsers.BehavioralComponents.Extensions;

internal static partial class BrowserLogExtensions
{
    [LoggerMessage(
        EventId = LogEventIds.Update.BrowserPartialDownloadCleanupFailed,
        Level = LogLevel.Warning,
        Message = "Partial installer download for {BrowserName} could not be removed.")]
    internal static partial void LogPartialDownloadCleanupFailed(this ILogger logger, Exception exception, string browserName);

    [LoggerMessage(
        EventId = LogEventIds.Update.BrowserInstallerCleanupFailed,
        Level = LogLevel.Warning,
        Message = "The browser installer could not be deleted after it ran.")]
    internal static partial void LogInstallerCleanupFailed(this ILogger logger, Exception exception);

    [LoggerMessage(
        EventId = LogEventIds.OperatingSystem.EdgeStartupBoostChanged,
        Level = LogLevel.Error,
        Message = "Toggling Edge startup boost to {ShouldEnable} failed.")]
    internal static partial void LogToggleStartupBoostFailed(this ILogger logger, Exception exception, bool shouldEnable);
}
