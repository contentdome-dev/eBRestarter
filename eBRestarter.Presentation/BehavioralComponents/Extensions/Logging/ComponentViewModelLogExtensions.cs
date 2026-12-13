using eBRestarter.Application.Browsers.ObjectArchetypes.Enums;
using eBRestarter.Application.Common.ObjectArchetypes.Constants;
using Microsoft.Extensions.Logging;

namespace eBRestarter.Presentation.BehavioralComponents.Extensions;

internal static partial class ComponentViewModelLogExtensions
{
    [LoggerMessage(
        EventId = LogEventIds.Browser.BrowserStartFailed,
        Level = LogLevel.Warning,
        Message = "Could not open the extension store for {BrowserType}; the browser did not start.")]
    internal static partial void LogOpenAddonStoreFailed(this ILogger logger, BrowserType browserType);

    [LoggerMessage(
        EventId = LogEventIds.Browser.BrowserProfileDiscoveryFailed,
        Level = LogLevel.Debug,
        Message = "Probing add-on status for {BrowserType} failed.",
        SkipEnabledCheck = true)]
    internal static partial void LogAddonStatusProbeFailed(this ILogger logger, Exception exception, BrowserType browserType);

    [LoggerMessage(
        EventId = LogEventIds.Update.BrowserInstallerCleanupFailed,
        Message = "{Details} for {BrowserName}.")]
    internal static partial void LogBrowserInstallerActivity(this ILogger logger, LogLevel level, Exception? exception, string details, string browserName);

    [LoggerMessage(
        EventId = LogEventIds.Update.UpdateDownloadUrlMissing,
        Level = LogLevel.Warning,
        Message = "No download URL is configured for {BrowserName}; the download was not started.")]
    internal static partial void LogDownloadUrlMissing(this ILogger logger, string browserName);

    [LoggerMessage(
        EventId = LogEventIds.UserInterface.ViewModelOperationFailed,
        Level = LogLevel.Debug,
        Message = "Reading network interface statistics failed.")]
    internal static partial void LogNetworkStatsReadFailed(this ILogger logger, Exception exception);

    [LoggerMessage(
        EventId = LogEventIds.Update.UpdateCheckFailed,
        Level = LogLevel.Error,
        Message = "Checking for application updates failed.")]
    internal static partial void LogUpdateCheckFailed(this ILogger logger, Exception exception);

    [LoggerMessage(
        EventId = LogEventIds.Update.UpdateDownloaded,
        Level = LogLevel.Error,
        Message = "Performing the application update failed.")]
    internal static partial void LogUpdateInstallFailed(this ILogger logger, Exception exception);
}
