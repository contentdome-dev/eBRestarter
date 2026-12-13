using Microsoft.Extensions.Logging;
using eBRestarter.Application.Common.ObjectArchetypes.Constants;

namespace eBRestarter.Application.RestartCycle.BehavioralComponents.Extensions;

internal static partial class RestartCycleLogExtensions
{
    [LoggerMessage(
        EventId = LogEventIds.RestarterCycle.RestartSchedulerStopped,
        Level = LogLevel.Debug,
        Message = "Restarter cycle was cancelled by an explicit stop request.")]
    internal static partial void LogCycleCancelled(this ILogger logger);

    [LoggerMessage(
        EventId = LogEventIds.RestarterCycle.CycleFaulted,
        Level = LogLevel.Error,
        Message = "The restarter cycle aborted with an unhandled fault.")]
    internal static partial void LogCycleFaulted(this ILogger logger, Exception exception);

    [LoggerMessage(
        EventId = LogEventIds.Browser.BrowserCleanupFailed,
        Level = LogLevel.Warning,
        Message = "The scheduled browser cleanup did not complete: {Reason}")]
    internal static partial void LogScheduledCleanupIncomplete(this ILogger logger, string reason);

    [LoggerMessage(
        EventId = LogEventIds.Configuration.ConfigurationSaveFailed,
        Level = LogLevel.Warning,
        Message = "The date of the next browser cleanup could not be saved; it applies until eBRestarter ends.")]
    internal static partial void LogNextCleanupDateSaveFailed(this ILogger logger, Exception exception);

    [LoggerMessage(
        EventId = LogEventIds.RestarterCycle.CycleInvalidSettings,
        Level = LogLevel.Warning,
        Message = "The restarter cycle cannot run with the current settings: {Reason}")]
    internal static partial void LogCycleInvalidSettings(this ILogger logger, string reason);
}
