using Microsoft.Extensions.Logging;
using eBRestarter.Application.Common.ObjectArchetypes.Constants;

namespace eBRestarter.Infrastructure.SystemInfo.BehavioralComponents.Extensions;

internal static partial class SystemInfoLogExtensions
{
    [LoggerMessage(
        EventId = LogEventIds.OperatingSystem.OsVersionReadFailed,
        Level = LogLevel.Error,
        Message = "{Reason}")]
    internal static partial void LogOsVersionReadFailed(this ILogger logger, Exception exception, string reason);

    [LoggerMessage(
        EventId = LogEventIds.OperatingSystem.DefaultBrowserMismatch,
        Level = LogLevel.Debug,
        Message = "Different browsers detected for HTTP ({Http}) and HTTPS ({Https}).",
        SkipEnabledCheck = true)]
    internal static partial void LogDifferentBrowsersDetected(this ILogger logger, string http, string https);

    [LoggerMessage(
        EventId = LogEventIds.OperatingSystem.RegistryReadFailed,
        Level = LogLevel.Warning,
        Message = "Unable to read the registry path: {Path}")]
    internal static partial void LogUnableToReadRegistryPath(this ILogger logger, Exception exception, string path);

    [LoggerMessage(
        EventId = LogEventIds.OperatingSystem.WmiQueryFailed,
        Level = LogLevel.Error,
        Message = "Error retrieving WMI data: {Class}.{Property}")]
    internal static partial void LogErrorRetrievingWmiData(this ILogger logger, Exception exception, string @class, string property);
}
