using eBRestarter.Application.Common.ObjectArchetypes.Constants;
using eBRestarter.Infrastructure.Api.ObjectArchetypes.Enums;
using Microsoft.Extensions.Logging;
using System.Net;

namespace eBRestarter.Infrastructure.Update.BehavioralComponents.Extensions;

internal static partial class UpdateLogExtensions
{
    [LoggerMessage(
        EventId = LogEventIds.Update.UpdateCheckFailed,
        Level = LogLevel.Warning,
        Message = "Update check failed: {ErrorKind} ({HttpStatusCode})")]
    internal static partial void LogUpdateCheckFailed(this ILogger logger, ApiErrorKind errorKind, HttpStatusCode? httpStatusCode);

    [LoggerMessage(
        EventId = LogEventIds.Update.UpdatePayloadTooLarge,
        Level = LogLevel.Warning,
        Message = "GitHub release payload exceeds maximum allowed size of 1 MB.")]
    internal static partial void LogUpdatePayloadTooLarge(this ILogger logger);

    [LoggerMessage(
        EventId = LogEventIds.Update.UpdateResponseParsingFailed,
        Level = LogLevel.Error,
        Message = "Error parsing the GitHub response.")]
    internal static partial void LogUpdateResponseParsingFailed(this ILogger logger, Exception exception);

    [LoggerMessage(
        EventId = LogEventIds.Update.UpdateDownloadUrlMissing,
        Level = LogLevel.Error,
        Message = "No download URL found in update information.")]
    internal static partial void LogUpdateDownloadUrlMissing(this ILogger logger);

    [LoggerMessage(
        EventId = LogEventIds.Update.UpdateDownloaded,
        Level = LogLevel.Information,
        Message = "Update downloaded to: {Path}")]
    internal static partial void LogUpdateDownloaded(this ILogger logger, string path);

    [LoggerMessage(
        EventId = LogEventIds.Update.UpdateInstallerNotCompleted,
        Level = LogLevel.Warning,
        Message = "Setup did not complete (exit code {ExitCode}); the application stays open.")]
    internal static partial void LogInstallerNotCompleted(this ILogger logger, int? exitCode);

    [LoggerMessage(
        EventId = LogEventIds.Security.SignatureVerificationRejected,
        Level = LogLevel.Error,
        Message = "Update aborted: the downloaded package {Path} does not carry a valid, trusted code signature. The file was deleted and NOT executed.")]
    internal static partial void LogSignatureVerificationRejected(this ILogger logger, string path);

    [LoggerMessage(
        EventId = LogEventIds.Security.DownloadSchemeRejected,
        Level = LogLevel.Error,
        Message = "Refusing update download: {Url} does not use HTTPS.")]
    internal static partial void LogDownloadSchemeRejected(this ILogger logger, string url);

    [LoggerMessage(
        EventId = LogEventIds.Security.DownloadHostRejected,
        Level = LogLevel.Error,
        Message = "Refusing update download: {Url} does not point to an approved GitHub release host.")]
    internal static partial void LogDownloadHostRejected(this ILogger logger, string url);

    [LoggerMessage(
        EventId = LogEventIds.Update.UpdateStagingCleanupFailed,
        Level = LogLevel.Warning,
        Message = "The folder of the downloaded update {Path} could not be deleted.")]
    internal static partial void LogStagingDirectoryNotDeleted(this ILogger logger, Exception exception, string path);
}
