using Microsoft.Extensions.Logging;
using eBRestarter.Application.Common.ObjectArchetypes.Constants;

namespace eBRestarter.Application.ComputerRestart.BehavioralComponents.Extensions;

internal static partial class ComputerRestartLogExtensions
{
    [LoggerMessage(
        EventId = LogEventIds.RestarterCycle.RestartSchedulerStarted,
        Level = LogLevel.Information,
        Message = "Computer Restart Scheduler started.")]
    internal static partial void LogSchedulerStarted(this ILogger logger);

    [LoggerMessage(
        EventId = LogEventIds.RestarterCycle.RestartSchedulerTaskCancelled,
        Level = LogLevel.Debug,
        Message = "Restart scheduler background task was cancelled during shutdown.")]
    internal static partial void LogSchedulerTaskCancelled(this ILogger logger);

    [LoggerMessage(
        EventId = LogEventIds.RestarterCycle.RestartSchedulerStopped,
        Level = LogLevel.Information,
        Message = "Computer Restart Scheduler stopped.")]
    internal static partial void LogSchedulerStopped(this ILogger logger);

    [LoggerMessage(
        EventId = LogEventIds.RestarterCycle.RestartSchedulerLoopCancelled,
        Level = LogLevel.Debug,
        Message = "Restart scheduler loop was requested to terminate.")]
    internal static partial void LogSchedulerLoopCancelled(this ILogger logger);

    [LoggerMessage(
        EventId = LogEventIds.RestarterCycle.RestartSchedulerLoopFaulted,
        Level = LogLevel.Error,
        Message = "An unhandled fault occurred within the restart scheduler loop runtime.")]
    internal static partial void LogSchedulerLoopFaulted(this ILogger logger, Exception exception);

    [LoggerMessage(
        EventId = LogEventIds.RestarterCycle.RestartCheckFailed,
        Level = LogLevel.Error,
        Message = "Checking the computer restart schedule failed; the scheduler checks again at the next tick.")]
    internal static partial void LogRestartCheckFailed(this ILogger logger, Exception exception);

    [LoggerMessage(
        EventId = LogEventIds.RestarterCycle.RestartCheckFailedRepeated,
        Level = LogLevel.Debug,
        Message = "Checking the computer restart schedule failed again ({FailedChecks} times in a row): {Reason}")]
    internal static partial void LogRestartCheckFailedAgain(this ILogger logger, int failedChecks, string reason);

    [LoggerMessage(
        EventId = LogEventIds.RestarterCycle.RestartSlotMissed,
        Level = LogLevel.Warning,
        Message = "Missed the targeted automated computer restart slot scheduled at {Target}. Recalculating new target execution window...")]
    internal static partial void LogRestartSlotMissed(this ILogger logger, DateTime target);

    [LoggerMessage(
        EventId = LogEventIds.RestarterCycle.RestartNextDateSaveFailed,
        Level = LogLevel.Error,
        Message = "The date of the next computer restart could not be saved; this restart is skipped so that the computer does not restart again right after it.")]
    internal static partial void LogNextRestartDateSaveFailed(this ILogger logger, Exception exception);

    [LoggerMessage(
        EventId = LogEventIds.RestarterCycle.RestartSequenceInitiated,
        Level = LogLevel.Warning,
        Message = "Initiating automated computer system hardware restart sequence...")]
    internal static partial void LogRestartSequenceInitiated(this ILogger logger);

    [LoggerMessage(
        EventId = LogEventIds.RestarterCycle.RestartClosingApplications,
        Level = LogLevel.Information,
        Message = "Requesting graceful closure across all active desktop applications windows...")]
    internal static partial void LogClosingApplications(this ILogger logger);

    [LoggerMessage(
        EventId = LogEventIds.RestarterCycle.RestartDispatchingReboot,
        Level = LogLevel.Information,
        Message = "Dispatching system level hardware reboot instruction sets...")]
    internal static partial void LogDispatchingReboot(this ILogger logger);

    [LoggerMessage(
        EventId = LogEventIds.RestarterCycle.RestartRebootNotAccepted,
        Level = LogLevel.Error,
        Message = "Windows did not accept the restart; eBRestarter keeps running.")]
    internal static partial void LogRebootNotAccepted(this ILogger logger);

    [LoggerMessage(
        EventId = LogEventIds.RestarterCycle.RestartSequenceFailed,
        Level = LogLevel.Critical,
        Message = "A fatal fault aborted the smooth processing execution tracking tasks during the machine reboot phase sequence.")]
    internal static partial void LogRestartSequenceFatalFault(this ILogger logger, Exception exception);
}
