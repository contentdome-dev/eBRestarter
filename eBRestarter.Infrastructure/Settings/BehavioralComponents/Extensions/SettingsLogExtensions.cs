using Microsoft.Extensions.Logging;
using eBRestarter.Application.Common.ObjectArchetypes.Constants;

namespace eBRestarter.Infrastructure.Settings.BehavioralComponents.Extensions;

internal static partial class SettingsLogExtensions
{
    [LoggerMessage(
        EventId = LogEventIds.Configuration.ConfigurationReadRetried,
        Level = LogLevel.Debug,
        Message = "The configuration file {Path} is locked; reading it again.")]
    internal static partial void LogConfigurationReadRetried(this ILogger logger, Exception exception, string path);

    [LoggerMessage(
        EventId = LogEventIds.Configuration.ConfigurationSaved,
        Level = LogLevel.Debug,
        Message = "Configuration saved to {Path}.")]
    internal static partial void LogConfigurationSaved(this ILogger logger, string path);

    [LoggerMessage(
        EventId = LogEventIds.Configuration.ConfigurationInvalidJson,
        Level = LogLevel.Warning,
        Message = "The configuration file {Path} contains invalid JSON.")]
    internal static partial void LogConfigurationCorrupted(this ILogger logger, Exception exception, string path);

    [LoggerMessage(
        EventId = LogEventIds.Configuration.ConfigurationRestored,
        Level = LogLevel.Warning,
        Message = "The configuration {Path} was restored from its backup.")]
    internal static partial void LogConfigurationRestoredFromBackup(this ILogger logger, string path);

    [LoggerMessage(
        EventId = LogEventIds.Configuration.ConfigurationReset,
        Level = LogLevel.Warning,
        Message = "No readable configuration found; default settings were written to {Path}.")]
    internal static partial void LogConfigurationCreated(this ILogger logger, string path);

    [LoggerMessage(
        EventId = LogEventIds.Configuration.ConfigurationLoadFailed,
        Level = LogLevel.Warning,
        Message = "The corrupted configuration file {Path} could not be moved aside.")]
    internal static partial void LogCorruptFileNotMoved(this ILogger logger, Exception exception, string path);

    [LoggerMessage(
        EventId = LogEventIds.Configuration.ApiKeyNotDecryptable,
        Level = LogLevel.Warning,
        Message = "The API key could not be decrypted (possibly a different machine or user). It must be entered again.")]
    internal static partial void LogKeyNotDecryptable(this ILogger logger);

    [LoggerMessage(
        EventId = LogEventIds.Configuration.ApiKeyDecryptionFailed,
        Level = LogLevel.Error,
        Message = "Error while decrypting the API key.")]
    internal static partial void LogDecryptionFailed(this ILogger logger, Exception exception);
}
