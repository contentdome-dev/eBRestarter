using System.ComponentModel;
using System.Net.Http;
using Microsoft.Extensions.Logging;
using eBRestarter.Application.Common.ObjectArchetypes.Constants;
using eBRestarter.Application.Settings.ObjectArchetypes.Exceptions;
using eBRestarter.Application.Settings.Ports.Inbound;
using eBRestarter.Presentation.BehavioralComponents.Extensions;
using eBRestarter.Presentation.BehavioralComponents.Providers.Interfaces;
using eBRestarter.Presentation.BehavioralComponents.Services.Interfaces;
using eBRestarter.Presentation.ObjectArchetypes.Enums;

namespace eBRestarter.Presentation.BehavioralComponents.Handlers;

/// <summary>
/// Decides whether an exception that reached the UI thread may end eBRestarter.
/// </summary>
/// <remarks>
/// Ending the app would also end the surf cycle and the computer restart scheduler. Failures of the surroundings,
/// such as a locked settings file or a lost connection, therefore only produce a message. Programming errors still
/// end the app, because its state can no longer be trusted.
/// <para>
/// Settings that could not be saved are reported through the settings store as well: a change made through data
/// binding, such as the theme or a slider, never passes its exception on to <see cref="TryHandle"/>.
/// </para>
/// </remarks>
public sealed partial class UnhandledUiExceptionHandler
{
    private const string ErrorTitleKey = "General_Error";
    private const string SettingsNotSavedMessageKey = "Settings_NotSaved_Message";
    private const string SettingsNotSavedTitleKey = "Settings_NotSaved_Title";
    private const string UnexpectedErrorKey = "General_UnexpectedErrorSeeLog";

    private readonly IDialogService _dialogService;
    private readonly ILocalizationProvider _localization;
    private readonly ILogger<UnhandledUiExceptionHandler> _logger;
    private readonly IInboundPortSettingsStore _settingsStore;
    private readonly IUiDispatcher _uiDispatcher;

    // A slider writes the settings at every step, so one failure can arrive many times in a row.
    private int _isMessagePending;

    public UnhandledUiExceptionHandler(
        IDialogService dialogService,
        ILocalizationProvider localization,
        ILogger<UnhandledUiExceptionHandler> logger,
        IInboundPortSettingsStore settingsStore,
        IUiDispatcher uiDispatcher)
    {
        _dialogService = dialogService;
        _localization = localization;
        _logger = logger;
        _settingsStore = settingsStore;
        _uiDispatcher = uiDispatcher;
    }

    /// <summary>
    /// From now on tells the user about every settings change that could not be saved, whichever thread made it.
    /// </summary>
    public void StartReportingFailedSaves()
    {
        _settingsStore.SaveFailed -= OnSaveFailed;
        _settingsStore.SaveFailed += OnSaveFailed;
    }

    /// <summary>
    /// Handles recoverable UI-thread exceptions by logging them and showing a message to the user.
    /// </summary>
    /// <returns><see langword="true"/> if eBRestarter can keep running; the user then gets a message.</returns>
    public bool TryHandle(Exception exception)
    {
        ArgumentNullException.ThrowIfNull(exception);

        bool settingsNotSaved = CausesOf(exception).Any(cause => cause is SettingsNotSavedException);

        if (!settingsNotSaved && !CausesOf(exception).Any(IsFailureOfTheSurroundings))
        {
            return false;
        }

        LogRecovered(exception);

        if (settingsNotSaved)
        {
            ShowOnce(SettingsNotSavedTitleKey, SettingsNotSavedMessageKey, DialogIcon.Warning);
        }
        else
        {
            ShowOnce(ErrorTitleKey, UnexpectedErrorKey, DialogIcon.Error);
        }

        return true;
    }

    private void OnSaveFailed(object? sender, SettingsNotSavedException exception)
    {
        LogSettingsNotSaved(exception);
        ShowOnce(SettingsNotSavedTitleKey, SettingsNotSavedMessageKey, DialogIcon.Warning);
    }

    private static bool IsFailureOfTheSurroundings(Exception cause)
    {
        return cause is IOException or UnauthorizedAccessException or Win32Exception or HttpRequestException or TimeoutException;
    }

    private static IEnumerable<Exception> CausesOf(Exception exception)
    {
        for (Exception? cause = exception; cause is not null; cause = cause.InnerException)
        {
            yield return cause;
        }
    }

    private void ShowOnce(string titleKey, string messageKey, DialogIcon icon)
    {
        if (Interlocked.Exchange(ref _isMessagePending, 1) == 1)
        {
            return;
        }

        if (!_uiDispatcher.TryEnqueue(() => ShowAsync(titleKey, messageKey, icon).Forget(_logger, nameof(ShowAsync))))
        {
            Volatile.Write(ref _isMessagePending, 0);
        }
    }

    private async Task ShowAsync(string titleKey, string messageKey, DialogIcon icon)
    {
        try
        {
            await _dialogService.ShowMessageAsync(_localization.RetrieveString(titleKey), _localization.RetrieveString(messageKey), icon);
        }
        finally
        {
            Volatile.Write(ref _isMessagePending, 0);
        }
    }

    [LoggerMessage(EventId = LogEventIds.UserInterface.UiExceptionRecovered, Level = LogLevel.Error,
        Message = "An error reached the UI thread; eBRestarter keeps running and shows a message.")]
    private partial void LogRecovered(Exception exception);

    [LoggerMessage(EventId = LogEventIds.Configuration.ConfigurationSaveFailed, Level = LogLevel.Warning,
        Message = "The settings could not be saved. The change applies until eBRestarter ends; the user is told.")]
    private partial void LogSettingsNotSaved(Exception exception);
}
