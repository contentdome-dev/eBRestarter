using eBRestarter.Application.Common.ObjectArchetypes.Constants;
using Microsoft.Extensions.Logging;

namespace eBRestarter.Infrastructure.Platform.BehavioralComponents.Extensions;

internal static partial class PlatformLogExtensions
{
    [LoggerMessage(
        EventId = LogEventIds.Security.SignatureVerificationRejected,
        Level = LogLevel.Error,
        Message = "Signature verification failed for {Path} (WinVerifyTrust returned 0x{Status}). The file is unsigned, tampered with, or its certificate chain is not trusted.")]
    internal static partial void LogSignatureRejected(this ILogger logger, string path, string status);

    [LoggerMessage(
        EventId = LogEventIds.Security.SignatureVerificationErrored,
        Level = LogLevel.Error,
        Message = "Unexpected error while verifying the code signature of {Path}.")]
    internal static partial void LogVerificationError(this ILogger logger, Exception exception, string path);

    [LoggerMessage(
        EventId = LogEventIds.Configuration.ApiKeyDecryptionFailed,
        Message = "{Reason}")]
    internal static partial void LogApiKeyDecryptionFailed(this ILogger logger, LogLevel level, Exception? exception, string reason);

    [LoggerMessage(
        EventId = LogEventIds.OperatingSystem.ExplorerOpened,
        Level = LogLevel.Debug,
        Message = "Explorer opened in: {Path}",
        SkipEnabledCheck = true)]
    internal static partial void LogExplorerOpened(this ILogger logger, string path);

    [LoggerMessage(
        EventId = LogEventIds.OperatingSystem.ExplorerOpenFailed,
        Level = LogLevel.Error,
        Message = "Error opening Explorer: {Path}")]
    internal static partial void LogExplorerOpenFailed(this ILogger logger, Exception exception, string path);

    [LoggerMessage(
        EventId = LogEventIds.OperatingSystem.ProcessStarted,
        Level = LogLevel.Debug,
        Message = "{Details}",
        SkipEnabledCheck = true)]
    internal static partial void LogProcessStarted(this ILogger logger, string details);

    [LoggerMessage(
        EventId = LogEventIds.OperatingSystem.ProcessStartFailed,
        Level = LogLevel.Error,
        Message = "Error starting the EXE: {Path}")]
    internal static partial void LogProcessStartFailed(this ILogger logger, Exception exception, string path);

    [LoggerMessage(
        EventId = LogEventIds.OperatingSystem.InstallerNotStarted,
        Level = LogLevel.Warning,
        Message = "{Details}",
        SkipEnabledCheck = true)]
    internal static partial void LogProcessNotStarted(this ILogger logger, string details);

    [LoggerMessage(
        EventId = LogEventIds.OperatingSystem.InstallerOutputReceived,
        Message = "MSI Installer {Kind}: {Output}",
        SkipEnabledCheck = true)]
    internal static partial void LogInstallerOutputReceived(this ILogger logger, LogLevel level, string kind, string output);

    [LoggerMessage(
        EventId = LogEventIds.OperatingSystem.InstallerStartFailed,
        Level = LogLevel.Error,
        Message = "Error starting the MSI installer: {Path}")]
    internal static partial void LogInstallerStartFailed(this ILogger logger, Exception exception, string path);

    [LoggerMessage(
        EventId = LogEventIds.OperatingSystem.ProcessShutdownRequested,
        Level = LogLevel.Information,
        Message = "Shutting down computer (Restart)...")]
    internal static partial void LogProcessShutdownRequested(this ILogger logger);

    [LoggerMessage(
        EventId = LogEventIds.OperatingSystem.ProcessShutdownFailed,
        Level = LogLevel.Error,
        Message = "{Details}")]
    internal static partial void LogProcessShutdownFailed(this ILogger logger, Exception? exception, string details);

    [LoggerMessage(
        EventId = LogEventIds.OperatingSystem.ProcessTerminated,
        Level = LogLevel.Debug,
        Message = "Executable was terminated with exit code {ExitCode}: {Path}",
        SkipEnabledCheck = true)]
    internal static partial void LogProcessTerminated(this ILogger logger, int exitCode, string path);

    [LoggerMessage(
        EventId = LogEventIds.OperatingSystem.ProcessCloseRequestFailed,
        Message = "{Details}")]
    internal static partial void LogProcessCloseActivity(this ILogger logger, LogLevel level, Exception? exception, string details);

    [LoggerMessage(
        EventId = LogEventIds.OperatingSystem.ProcessesClosedGracefully,
        Level = LogLevel.Debug,
        Message = "All programs were successfully closed gracefully.",
        SkipEnabledCheck = true)]
    internal static partial void LogProcessesClosedGracefully(this ILogger logger);

    [LoggerMessage(
        EventId = LogEventIds.OperatingSystem.ProcessCloseTimeout,
        Level = LogLevel.Warning,
        Message = "Timeout reached while waiting for programs to terminate.",
        SkipEnabledCheck = true)]
    internal static partial void LogProcessCloseTimeout(this ILogger logger, Exception exception);

    [LoggerMessage(
        EventId = LogEventIds.OperatingSystem.ProcessExitWaitFailed,
        Level = LogLevel.Warning,
        Message = "Could not wait for {Name} to close; the restart continues without waiting for it.")]
    internal static partial void LogProcessExitWaitFailed(this ILogger logger, Exception exception, string name);

    [LoggerMessage(
        EventId = LogEventIds.OperatingSystem.AutoStartDisabled,
        Level = LogLevel.Information,
        Message = "Autostart entry for 'eBRestarter' removed.")]
    internal static partial void LogAutostartRemoved(this ILogger logger);

    [LoggerMessage(
        EventId = LogEventIds.OperatingSystem.AutoStartEnabled,
        Level = LogLevel.Information,
        Message = "Autostart entry for 'eBRestarter' successfully created.")]
    internal static partial void LogAutostartCreated(this ILogger logger);

    [LoggerMessage(
        EventId = LogEventIds.OperatingSystem.EdgeStartupBoostReadFailed,
        Level = LogLevel.Warning,
        Message = "Could not read Edge Startup Boost status.")]
    internal static partial void LogCouldNotReadEdgePolicy(this ILogger logger, Exception exception);

    [LoggerMessage(
        EventId = LogEventIds.OperatingSystem.AutoStartStatusReadFailed,
        Level = LogLevel.Error,
        Message = "{Reason}")]
    internal static partial void LogAutoStartStatusReadFailed(this ILogger logger, Exception exception, string reason);

    [LoggerMessage(
        EventId = LogEventIds.Security.PasswordlessModeChanged,
        Level = LogLevel.Information,
        Message = "AutoLogon setting set to {State} (RegValue: {Value}).",
        SkipEnabledCheck = true)]
    internal static partial void LogAutoLogonSettingChanged(this ILogger logger, string state, int value);

    [LoggerMessage(
        EventId = LogEventIds.OperatingSystem.EdgeStartupBoostChanged,
        Level = LogLevel.Information,
        Message = "Edge Startup Boost set to {State} (Value: {Value}).",
        SkipEnabledCheck = true)]
    internal static partial void LogEdgeStartupBoostChanged(this ILogger logger, string state, int value);
}
