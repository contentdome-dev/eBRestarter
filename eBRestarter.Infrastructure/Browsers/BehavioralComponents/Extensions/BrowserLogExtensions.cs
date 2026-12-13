using Microsoft.Extensions.Logging;
using eBRestarter.Application.Browsers.ObjectArchetypes.Enums;
using eBRestarter.Application.Common.ObjectArchetypes.Constants;

namespace eBRestarter.Infrastructure.Browsers.BehavioralComponents.Extensions;

internal static partial class BrowserLogExtensions
{
    [LoggerMessage(
        EventId = LogEventIds.Browser.BrowserExecutableNotFound,
        Level = LogLevel.Warning,
        Message = "{BrowserType} was not started because no installed executable could be located.")]
    internal static partial void LogBrowserExecutableMissing(this ILogger logger, BrowserType browserType);

    [LoggerMessage(
        EventId = LogEventIds.Browser.BrowserStarting,
        Level = LogLevel.Debug,
        Message = "Starting {BrowserType} with URL {Url}...")]
    internal static partial void LogStartingBrowser(this ILogger logger, BrowserType browserType, string url);

    [LoggerMessage(
        EventId = LogEventIds.Browser.BrowserStartFailed,
        Level = LogLevel.Error,
        Message = "Error while starting {BrowserType}")]
    internal static partial void LogBrowserStartFailed(this ILogger logger, Exception exception, BrowserType browserType);

    [LoggerMessage(
        EventId = LogEventIds.Browser.BrowserVersionParsingTimedOut,
        Level = LogLevel.Warning,
        Message = "Regex matching timed out while evaluating browser version for {BrowserType}. Falling back to default version.")]
    internal static partial void LogBrowserVersionParsingTimedOut(this ILogger logger, Exception exception, BrowserType browserType);

    [LoggerMessage(
        EventId = LogEventIds.Browser.BrowserProfileDiscoveryFailed,
        Level = LogLevel.Debug,
        Message = "Could not retrieve additional profile folders for Chromium user data path {UserDataRoot}")]
    internal static partial void LogBrowserProfileDiscoveryFailed(this ILogger logger, Exception exception, string userDataRoot);

    [LoggerMessage(
        EventId = LogEventIds.UserInterface.ExtensionConfigReadFailed,
        Level = LogLevel.Warning,
        Message = "The TabRestarter configuration {Path} could not be read; defaults are used.")]
    internal static partial void LogConfigUnreadable(this ILogger logger, Exception exception, string path);

    [LoggerMessage(
        EventId = LogEventIds.Browser.BrowserTypeNotSupported,
        Level = LogLevel.Warning,
        Message = "Browser type {Type} is currently not supported by the factory implementation.")]
    internal static partial void LogBrowserTypeNotSupported(this ILogger logger, Exception exception, BrowserType type);

    [LoggerMessage(
        EventId = LogEventIds.Browser.BrowserDetailEvaluationFailed,
        Level = LogLevel.Error,
        Message = "An error occurred while evaluating details for browser type {Type}")]
    internal static partial void LogErrorEvaluatingBrowserDetails(this ILogger logger, Exception exception, BrowserType type);

    [LoggerMessage(
        EventId = LogEventIds.UserInterface.ExtensionObsoleteFileNotRemoved,
        Level = LogLevel.Warning,
        Message = "The file {File} of an older TabRestarter extension could not be removed from the deployed copy.")]
    internal static partial void LogObsoleteFileNotRemoved(this ILogger logger, Exception exception, string file);

    [LoggerMessage(
        EventId = LogEventIds.Browser.BrowserCloseRequested,
        Level = LogLevel.Debug,
        Message = "Requested browser process {ProcessId} to close its main window.")]
    internal static partial void LogCloseRequested(this ILogger logger, int processId);

    [LoggerMessage(
        EventId = LogEventIds.Browser.BrowserForceTerminated,
        Level = LogLevel.Information,
        Message = "Browser process {ProcessId} did not close within the grace period and was terminated.")]
    internal static partial void LogForceTerminated(this ILogger logger, int processId);

    [LoggerMessage(
        EventId = LogEventIds.Browser.BrowserTerminationFailed,
        Level = LogLevel.Warning,
        Message = "Terminating browser process {ProcessId} failed.")]
    internal static partial void LogTerminationFailed(this ILogger logger, Exception exception, int processId);

    [LoggerMessage(
        EventId = LogEventIds.Browser.BrowserProcessQueryFailed,
        Level = LogLevel.Warning,
        Message = "Querying the command lines of {ExecutableName} processes failed.")]
    internal static partial void LogProcessQueryFailed(this ILogger logger, Exception exception, string executableName);
}
