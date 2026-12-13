using Microsoft.Extensions.Logging;
using eBRestarter.Application.Common.ObjectArchetypes.Constants;

namespace eBRestarter.Presentation.BehavioralComponents.Extensions;

internal static partial class PageViewModelLogExtensions
{
    [LoggerMessage(
        EventId = LogEventIds.Api.EarningsRetrievalFailed,
        Level = LogLevel.Error,
        Message = "Refreshing the earnings overview failed.")]
    internal static partial void LogEarningsRefreshFailed(this ILogger logger, Exception exception);

    [LoggerMessage(
        EventId = LogEventIds.OperatingSystem.WmiQueryFailed,
        Level = LogLevel.Error,
        Message = "Loading hardware and operating system information failed.")]
    internal static partial void LogSystemInfoLoadFailed(this ILogger logger, Exception exception);

    [LoggerMessage(
        EventId = LogEventIds.UserInterface.ViewModelOperationFailed,
        Level = LogLevel.Error,
        Message = "Opening the browser extension folder failed.")]
    internal static partial void LogOpenExtensionFolderFailed(this ILogger logger, Exception exception);

    [LoggerMessage(
        EventId = LogEventIds.UserInterface.ExtensionConfigWriteFailed,
        Level = LogLevel.Error,
        Message = "Writing the browser extension configuration failed.")]
    internal static partial void LogExtensionConfigWriteFailed(this ILogger logger, Exception exception);

    [LoggerMessage(
        EventId = LogEventIds.OperatingSystem.AutoStartOperationFailed,
        Level = LogLevel.Error,
        Message = "Changing the autostart of eBRestarter failed.")]
    internal static partial void LogAutoStartChangeFailed(this ILogger logger, Exception exception);

    [LoggerMessage(
        EventId = LogEventIds.Browser.BrowserProfileDiscoveryFailed,
        Level = LogLevel.Error,
        Message = "Checking for installed browsers failed.")]
    internal static partial void LogBrowserDiscoveryFailed(this ILogger logger, Exception exception);
}
