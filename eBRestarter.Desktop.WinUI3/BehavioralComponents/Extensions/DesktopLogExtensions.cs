using System;
using Microsoft.Extensions.Logging;
using Windows.ApplicationModel.Core;
using eBRestarter.Application.Common.ObjectArchetypes.Constants;

namespace eBRestarter.Desktop.WinUI3.BehavioralComponents.Extensions;

internal static partial class DesktopLogExtensions
{
    [LoggerMessage(
        EventId = LogEventIds.UserInterface.StartupConfigurationFailed,
        Level = LogLevel.Warning,
        Message = "Loading the startup configuration failed; falling back to the default language.")]
    internal static partial void LogStartupConfigurationFailed(this ILogger logger, Exception exception);

    [LoggerMessage(
        EventId = LogEventIds.UserInterface.AppSettingsFileUnreadable,
        Level = LogLevel.Warning,
        Message = "appsettings.json could not be read; the app uses its default settings.")]
    internal static partial void LogSettingsFileUnreadable(this ILogger logger, Exception exception);

    [LoggerMessage(
        EventId = LogEventIds.UserInterface.SchedulerStartFailed,
        Level = LogLevel.Error,
        Message = "Starting the computer restart scheduler failed; scheduled restarts will not run.")]
    internal static partial void LogSchedulerStartFailed(this ILogger logger, Exception exception);

    [LoggerMessage(
        EventId = LogEventIds.UserInterface.ThemeLoadFailed,
        Level = LogLevel.Warning,
        Message = "Applying the configured theme failed; the default theme stays active.")]
    internal static partial void LogThemeLoadFailed(this ILogger logger, Exception exception);

    [LoggerMessage(
        EventId = LogEventIds.UserInterface.ViewModelOperationFailed,
        Level = LogLevel.Error,
        Message = "Displaying the startup scheduler failure dialog failed.")]
    internal static partial void LogStartupSchedulerDialogFailed(this ILogger logger, Exception exception);

    [LoggerMessage(
        EventId = LogEventIds.UserInterface.UnhandledUiException,
        Level = LogLevel.Critical,
        Message = "Unhandled exception reached the UI thread; the application is terminating.")]
    internal static partial void LogUnhandledUiException(this ILogger logger, Exception? exception);

    [LoggerMessage(
        EventId = LogEventIds.RestarterCycle.FireAndForgetTaskFaulted,
        Level = LogLevel.Error,
        Message = "A fire-and-forget task faulted and its result was never observed.")]
    internal static partial void LogUnobservedTaskException(this ILogger logger, Exception exception);

    [LoggerMessage(
        EventId = LogEventIds.UserInterface.UnhandledAppDomainException,
        Level = LogLevel.Critical,
        Message = "Unhandled exception occurred in AppDomain (IsTerminating: {IsTerminating}); the application is terminating.")]
    internal static partial void LogUnhandledAppDomainException(this ILogger logger, Exception exception, bool isTerminating);

    [LoggerMessage(
        EventId = LogEventIds.UserInterface.UnhandledAppDomainObject,
        Level = LogLevel.Critical,
        Message = "Unhandled non-Exception object occurred in AppDomain: {ExceptionObject} (IsTerminating: {IsTerminating}); the application is terminating.")]
    internal static partial void LogUnhandledAppDomainObject(this ILogger logger, string? exceptionObject, bool isTerminating);

    [LoggerMessage(
        EventId = LogEventIds.UserInterface.HostDisposeFailed,
        Level = LogLevel.Error,
        Message = "Disposing the application host during shutdown failed.")]
    internal static partial void LogHostDisposeFailed(this ILogger logger, Exception exception);

    [LoggerMessage(
        EventId = LogEventIds.UserInterface.AppRestartRefused,
        Level = LogLevel.Warning,
        Message = "Windows refused to restart eBRestarter: {Reason}.")]
    internal static partial void LogRestartRefused(this ILogger logger, AppRestartFailureReason reason);
}
