using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;
using eBRestarter.Application.Browsers.BehavioralComponents.Helpers;
using eBRestarter.Application.Browsers.ObjectArchetypes.Enums;
using eBRestarter.Application.Browsers.Ports.Inbound;
using eBRestarter.Application.Cleanup.ObjectArchetypes.DTOs;
using eBRestarter.Application.Cleanup.ObjectArchetypes.Enums;
using eBRestarter.Application.Cleanup.UseCases;
using eBRestarter.Application.Common.Attributes;
using eBRestarter.Application.Common.ObjectArchetypes.Constants;
using eBRestarter.Application.Settings.Ports.Inbound;
using eBRestarter.Presentation.BehavioralComponents.Providers.Interfaces;
using eBRestarter.Application.Browsers.ObjectArchetypes.Models;

namespace eBRestarter.Presentation.UIStateComponents.ViewModels.Dialogs;

/// <summary>
/// Manual cleanup of cache and cookies of the eBRestarter browser profile.
/// </summary>
public sealed partial class ViewModelDeleteBrowserContent : ObservableObject
{
    private const int DefaultProgressMaximumValue = 100;
    private const string InitialProgressTextDisplay = "0 %";
    private const string KeyAnalyzing = "Cleanup_Analyzing";
    private const string KeyBrowserRunning = "Cleanup_BrowserRunning";
    private const string KeyCanceledByUser = "Cleanup_CanceledByUser";
    private const string KeyCanceling = "Cleanup_Canceling";
    private const string KeyClosingBrowser = "Cleanup_ClosingBrowser";
    private const string KeyConfigError = "Cleanup_ConfigError";
    private const string KeyFailed = "Cleanup_Failed";
    private const string KeyFinished = "Cleanup_Finished";
    private const string KeyFinishedWithLeftovers = "Cleanup_FinishedWithLeftovers";
    private const string KeyLoading = "Cleanup_Loading";
    private const string KeyNoPaths = "Cleanup_NoPaths";
    private const string KeyReady = "Cleanup_Ready";
    private const string KeyRunning = "Cleanup_Running";

    private readonly DeleteBrowserContentUseCase _deleteBrowserContentUseCase;
    private readonly ILocalizationProvider _localization;
    private readonly ILogger<ViewModelDeleteBrowserContent> _logger;

    private readonly bool _isBrowserKnown;
    private readonly BrowserType _selectedBrowserType;
    private CancellationTokenSource? _cancellationTokenSource;

    public ViewModelDeleteBrowserContent(
        IInboundPortBrowserCatalog browserCatalog,
        DeleteBrowserContentUseCase deleteBrowserContentUseCase,
        ILocalizationProvider localization,
        ILogger<ViewModelDeleteBrowserContent> logger,
        IInboundPortSettingsStore settingsStore)
    {
        _deleteBrowserContentUseCase = deleteBrowserContentUseCase;
        _localization = localization;
        _logger = logger;

        BrowserIconPath = string.Empty;
        BrowserName = _localization.RetrieveString(KeyLoading);
        ProgressText = InitialProgressTextDisplay;
        StatusText = _localization.RetrieveString(KeyReady);
        ProgressMaximum = DefaultProgressMaximumValue;
        IsDeleteCookiesChecked = true;
        IsDeleteInternetCacheChecked = true;

        string selectedBrowser = settingsStore.Current.Browser.Selected;

        // The same browser the surf cycle uses; an unknown name from an edited file blocks the cleanup instead of
        // cleaning an arbitrary profile.
        _isBrowserKnown = SurfBrowserHelper.TryResolve(selectedBrowser, out BrowserType browserType);

        if (_isBrowserKnown)
        {
            _selectedBrowserType = browserType;
            BrowserInfo description = browserCatalog.Describe(browserType);
            BrowserName = description.Name;
            BrowserIconPath = description.IconPath;
        }
        else
        {
            StatusText = string.Format(CultureInfo.CurrentCulture, _localization.RetrieveString(KeyConfigError), selectedBrowser);
        }
    }

    [ObservableProperty] public partial string BrowserIconPath { get; set; }
    [ObservableProperty] public partial string BrowserName { get; set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(StartCleaningCommand))]
    [NotifyCanExecuteChangedFor(nameof(CancelCleaningCommand))]
    public partial bool IsBusy { get; set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(StartCleaningCommand))]
    public partial bool IsDeleteCookiesChecked { get; set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(StartCleaningCommand))]
    public partial bool IsDeleteInternetCacheChecked { get; set; }

    [ObservableProperty] public partial bool IsProcessConflict { get; set; }
    [ObservableProperty] public partial double ProgressMaximum { get; set; }
    [ObservableProperty] public partial string ProgressText { get; set; }
    [ObservableProperty] public partial double ProgressValue { get; set; }
    [ObservableProperty] public partial string StatusText { get; set; }

    /// <summary>
    /// Called when the dialog is about to close. A running cleanup is cancelled first and keeps the dialog open until it
    /// has stopped: a hidden cleanup would go on unseen, and a reopened dialog could start a second one.
    /// </summary>
    /// <returns><see langword="true"/> if the dialog may close.</returns>
    public bool TryAllowClosing()
    {
        if (!IsBusy)
        {
            return true;
        }

        CancelCleaning();

        return false;
    }

    [RelayCommand(CanExecute = nameof(CanCancel))]
    private void CancelCleaning()
    {
        _cancellationTokenSource?.Cancel();
        StatusText = _localization.RetrieveString(KeyCanceling);
    }

    [RelayCommand]
    private void CancelConflict()
    {
        IsProcessConflict = false;
        StatusText = _localization.RetrieveString(KeyCanceledByUser);
    }

    [RelayCommand]
    private async Task ForceCloseAndContinueAsync()
    {
        IsProcessConflict = false;
        await ExecuteCleaningAsync(forceClose: true);
    }

    [RelayCommand(CanExecute = nameof(CanClean))]
    private async Task StartCleaningAsync()
    {
        if (!IsBusy)
        {
            await ExecuteCleaningAsync(forceClose: false);
        }
    }

    private bool CanCancel() => IsBusy;

    private bool CanClean() => _isBrowserKnown && !IsBusy && (IsDeleteCookiesChecked || IsDeleteInternetCacheChecked);

    [ExceptionBoundary(ExceptionBoundaryKind.ThreadRoot, Justification = "UI command boundary for browser cache cleanup execution.")]
    private async Task ExecuteCleaningAsync(bool forceClose)
    {
        IsBusy = true;
        _cancellationTokenSource?.Dispose();
        _cancellationTokenSource = new CancellationTokenSource();

        try
        {
            DeleteBrowserContentRequest request = new(
                BrowserType: _selectedBrowserType,
                DeleteCookies: IsDeleteCookiesChecked,
                DeleteCache: IsDeleteInternetCacheChecked,
                ForceCloseProcess: forceClose);

            Progress<DeleteBrowserContentProgress> progress = new(ApplyProgress);

            DeleteBrowserContentResult outcome = await _deleteBrowserContentUseCase.ExecuteAsync(request, progress, _cancellationTokenSource.Token);

            switch (outcome)
            {
                case DeleteBrowserContentSuccess { ItemsNotDeleted: > 0 } success:
                    StatusText = string.Format(CultureInfo.CurrentCulture, _localization.RetrieveString(KeyFinishedWithLeftovers), success.ItemsNotDeleted);
                    break;
                case DeleteBrowserContentProcessConflict:
                    StatusText = _localization.RetrieveString(KeyBrowserRunning);
                    IsProcessConflict = true;
                    break;
                case DeleteBrowserContentFailure failure:
                    string failureKey = KeyFailed;
                    if (failure.Reason == CleanupFailureReason.NothingToClean)
                    {
                        failureKey = KeyNoPaths;
                    }

                    StatusText = _localization.RetrieveString(failureKey);
                    break;
            }
        }
        catch (OperationCanceledException) when (_cancellationTokenSource?.IsCancellationRequested == true)
        {
            StatusText = _localization.RetrieveString(KeyCanceledByUser);
        }
        catch (Exception exception)
        {
            LogBrowserCleanupFailed(exception);
            StatusText = _localization.RetrieveString(KeyFailed);
        }
        finally
        {
            IsBusy = false;
            _cancellationTokenSource?.Dispose();
            _cancellationTokenSource = null;
        }
    }

    private void ApplyProgress(DeleteBrowserContentProgress progress)
    {
        StatusText = _localization.RetrieveString(progress.Stage switch
        {
            CleanupStage.ClosingBrowser => KeyClosingBrowser,
            CleanupStage.Analyzing => KeyAnalyzing,
            CleanupStage.Deleting => KeyRunning,
            _ => KeyFinished,
        });

        ProgressMaximum = progress.TotalSteps > 0 ? progress.TotalSteps : 1;
        ProgressValue = progress.CompletedSteps;

        if (progress.TotalSteps > 0)
        {
            ProgressText = $"{progress.CompletedSteps * 100 / progress.TotalSteps} %";
        }
    }

    [LoggerMessage(
        EventId = LogEventIds.Browser.BrowserCacheFileDeletionFailed,
        Level = LogLevel.Error,
        Message = "Browser cleanup failed unexpectedly.")]
    private partial void LogBrowserCleanupFailed(Exception exception);
}
