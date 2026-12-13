using Microsoft.Extensions.Logging;
using eBRestarter.Application.Common.ObjectArchetypes.Constants;

namespace eBRestarter.Infrastructure.Cleanup.BehavioralComponents.Extensions;

internal static partial class CleanupLogExtensions
{
    [LoggerMessage(
        EventId = LogEventIds.Browser.BrowserCacheDirectoryUnreadable,
        Level = LogLevel.Debug,
        Message = "Error while gathering files from directory: {Directory}")]
    internal static partial void LogDirectoryEnumerationFailed(
        this ILogger logger,
        Exception exception,
        string directory);

    [LoggerMessage(
        EventId = LogEventIds.Browser.BrowserCacheDirectoryNotRemoved,
        Level = LogLevel.Debug,
        Message = "Directory could not be deleted (it might not be empty): {Directory}")]
    internal static partial void LogDirectoryNotRemoved(
        this ILogger logger,
        Exception exception,
        string directory);

    [LoggerMessage(
        EventId = LogEventIds.Browser.BrowserCacheFileDeletionFailed,
        Level = LogLevel.Debug,
        Message = "Error while deleting file payload: {File}")]
    internal static partial void LogFileDeletionFailed(
        this ILogger logger,
        Exception exception,
        string file);

    [LoggerMessage(
        EventId = LogEventIds.Browser.BrowserCacheSingleFileDeletionFailed,
        Level = LogLevel.Warning,
        Message = "Error while deleting individual file: {File}")]
    internal static partial void LogSingleFileDeletionFailed(
        this ILogger logger,
        Exception exception,
        string file);

    [LoggerMessage(
        EventId = LogEventIds.Browser.BrowserCacheReparsePointSkipped,
        Level = LogLevel.Debug,
        Message = "Skipping reparse point (junction/symlink) {Directory} during cleanup to avoid deleting outside the cleanup root.")]
    internal static partial void LogReparsePointSkipped(
        this ILogger logger,
        string directory);

    [LoggerMessage(
        EventId = LogEventIds.Browser.BrowserCacheReparsePointEvaluationFailed,
        Level = LogLevel.Warning,
        Message = "Error while evaluating reparse point attributes for {Path}. Treating path as reparse point to prevent traversal outside cleanup root.")]
    internal static partial void LogReparsePointCheckFailed(
        this ILogger logger,
        Exception exception,
        string path);

    [LoggerMessage(
        EventId = LogEventIds.Browser.BrowserCacheFilesNotDeleted,
        Level = LogLevel.Warning,
        Message = "{Count} files or folders in {Directory} could not be deleted; they may be in use or protected.")]
    internal static partial void LogFilesNotDeleted(
        this ILogger logger,
        int count,
        string directory);
}
