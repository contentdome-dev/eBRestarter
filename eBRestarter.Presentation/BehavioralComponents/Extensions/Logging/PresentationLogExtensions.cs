using Microsoft.Extensions.Logging;
using eBRestarter.Application.Common.ObjectArchetypes.Constants;

namespace eBRestarter.Presentation.BehavioralComponents.Extensions;

internal static partial class PresentationLogExtensions
{
    [LoggerMessage(
        EventId = LogEventIds.RestarterCycle.FireAndForgetTaskFaulted,
        Level = LogLevel.Error,
        Message = "Fire-and-forget task {Context} faulted.")]
    internal static partial void LogFireAndForgetTaskFaulted(this ILogger logger, Exception exception, string context);

    [LoggerMessage(
        EventId = LogEventIds.UserInterface.UiExceptionRecovered,
        Level = LogLevel.Error,
        Message = "An error reached the UI thread; eBRestarter keeps running and shows a message.")]
    internal static partial void LogRecovered(this ILogger logger, Exception exception);

    [LoggerMessage(
        EventId = LogEventIds.Configuration.ConfigurationSaveFailed,
        Level = LogLevel.Warning,
        Message = "The settings could not be saved. The change applies until eBRestarter ends; the user is told.")]
    internal static partial void LogSettingsNotSaved(this ILogger logger, Exception exception);

    [LoggerMessage(
        EventId = LogEventIds.UserInterface.LocalizationLookupFailed,
        Level = LogLevel.Warning,
        Message = "Resource key {ResourceKey} could not be resolved ({Reason}); showing the bracketed key instead.")]
    internal static partial void LogLocalizationLookupFailed(this ILogger logger, Exception? exception, string resourceKey, string reason);

    [LoggerMessage(
        EventId = LogEventIds.Security.UnsafeUrlLaunchBlocked,
        Level = LogLevel.Warning,
        Message = "Blocked an attempt to shell-execute a non-web URL: {Url}")]
    internal static partial void LogUnsafeUrlBlocked(this ILogger logger, string url);

    [LoggerMessage(
        EventId = LogEventIds.OperatingSystem.ProcessStartFailed,
        Level = LogLevel.Error,
        Message = "Opening the web URL in the default browser failed.")]
    internal static partial void LogOpenFailed(this ILogger logger, Exception exception);
}
