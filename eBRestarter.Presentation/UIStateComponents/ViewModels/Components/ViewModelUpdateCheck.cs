using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using eBRestarter.Application.Common.Attributes;
using eBRestarter.Application.Update.ObjectArchetypes.DTOs;
using eBRestarter.Application.Update.ObjectArchetypes.Enums;
using eBRestarter.Application.Update.UseCases;
using eBRestarter.Presentation.BehavioralComponents.Extensions;
using eBRestarter.Presentation.BehavioralComponents.Providers.Interfaces;
using eBRestarter.Presentation.BehavioralComponents.Services.Interfaces;
using eBRestarter.Presentation.ObjectArchetypes.Enums;
using Microsoft.Extensions.Logging;
using System.Globalization;

namespace eBRestarter.Presentation.UIStateComponents.ViewModels.Components;

/// <summary>
/// Checks GitHub for a newer version and installs it on request; the options and the info center share it.
/// </summary>
public sealed partial class ViewModelUpdateCheck : ObservableObject
{
    private const string KeyUpdateAvailable = "Options_UpdateAvailable";
    private const string KeyUpdateAvailablePromptMessage = "Options_UpdatePrompt_Message";
    private const string KeyUpdateAvailableTitle = "Options_UpdateAvailable_Title";
    private const string KeyUpdateCheckErrorMessage = "Options_UpdateCheckError_Message";
    private const string KeyUpdateErrorTitle = "Options_UpdateError_Title";
    private const string KeyUpdateFailedMessage = "Options_UpdateFailed_Message";
    private const string KeyUpdateFailedTitle = "Options_UpdateFailed_Title";
    private const string KeyUpdateInstallerNotCompletedMessage = "Options_UpdateInstallerNotCompleted_Message";
    private const string KeyUpdateNoUpdateMessage = "Options_UpdateNoUpdate_Message";
    private const string KeyUpdateNoUpdateTitle = "Options_UpdateNoUpdate_Title";
    private const string KeyUpdateNotInstalledTitle = "Options_UpdateNotInstalled_Title";
    private const string KeyUpdateRejectedMessage = "Options_UpdateRejected_Message";
    private const string KeyVersionPrefix = "About_VersionPrefix";

    private readonly IDialogService _dialogService;
    private readonly ILocalizationProvider _localization;
    private readonly ILogger<ViewModelUpdateCheck> _logger;
    private readonly ManageApplicationUpdatesUseCase _manageApplicationUpdatesUseCase;

    public ViewModelUpdateCheck(
        IDialogService dialogService,
        ILocalizationProvider localization,
        ILogger<ViewModelUpdateCheck> logger,
        ManageApplicationUpdatesUseCase manageApplicationUpdatesUseCase)
    {
        _dialogService = dialogService;
        _localization = localization;
        _logger = logger;
        _manageApplicationUpdatesUseCase = manageApplicationUpdatesUseCase;

        VersionText = $"{_localization.RetrieveString(KeyVersionPrefix)} {_manageApplicationUpdatesUseCase.CurrentVersion}";
    }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(CheckForUpdatesCommand))]
    public partial bool IsCheckingForUpdates { get; set; }

    [ObservableProperty] public partial bool IsUpdateAvailable { get; set; }
    [ObservableProperty] public partial string UpdateMessage { get; set; } = string.Empty;

    /// <summary>
    /// The installed version, for example "Version: 2.0.0.0".
    /// </summary>
    public string VersionText { get; }

    [RelayCommand(CanExecute = nameof(CanCheckForUpdates))]
    [ExceptionBoundary(ExceptionBoundaryKind.ThreadRoot, Justification = "UI command boundary for manual application update check.")]
    private async Task CheckForUpdatesAsync()
    {
        IsCheckingForUpdates = true;

        try
        {
            CheckUpdateResponse response = await _manageApplicationUpdatesUseCase.CheckForUpdatesAsync();

            if (response.CheckFailed)
            {
                // The check says nothing about the version, so an earlier result stays.
                await ShowCheckErrorAsync();
            }
            else if (response.IsUpdateAvailable)
            {
                IsUpdateAvailable = true;

                UpdateMessage = string.Format(CultureInfo.CurrentCulture, _localization.RetrieveString(KeyUpdateAvailable), response.LatestVersion);

                string dialogMessage = string.Format(CultureInfo.CurrentCulture, _localization.RetrieveString(KeyUpdateAvailablePromptMessage), UpdateMessage);

                bool userWantsUpdate = await _dialogService.ShowConfirmationAsync(_localization.RetrieveString(KeyUpdateAvailableTitle), dialogMessage);

                if (userWantsUpdate)
                {
                    await PerformUpdateCoreAsync();
                }
            }
            else
            {
                await ShowUpToDateAsync();
            }
        }
        catch (Exception exception)
        {
            _logger.LogUpdateCheckFailed(exception);

            await ShowCheckErrorAsync();
        }
        finally
        {
            IsCheckingForUpdates = false;
        }
    }

    [RelayCommand]
    private async Task PerformUpdateAsync()
    {
        await PerformUpdateCoreAsync();
    }

    private bool CanCheckForUpdates()
    {
        return IsCheckingForUpdates is false;
    }

    [ExceptionBoundary(ExceptionBoundaryKind.ThreadRoot, Justification = "UI execution boundary for application update installation.")]
    private async Task PerformUpdateCoreAsync()
    {
        IsCheckingForUpdates = true;

        try
        {
            UpdateInstallOutcome outcome = await _manageApplicationUpdatesUseCase.PerformUpdateAsync();

            await ReportInstallOutcomeAsync(outcome);
        }
        catch (Exception exception)
        {
            _logger.LogUpdateInstallFailed(exception);

            await ShowLocalizedMessageAsync(KeyUpdateFailedTitle, KeyUpdateFailedMessage, DialogIcon.Error);
        }
        finally
        {
            IsCheckingForUpdates = false;
        }
    }

    // After a successful installation the app exits, so there is nothing to report.
    private async Task ReportInstallOutcomeAsync(UpdateInstallOutcome outcome)
    {
        switch (outcome)
        {
            case UpdateInstallOutcome.NoUpdateAvailable:
                await ShowUpToDateAsync();
                break;

            case UpdateInstallOutcome.CheckFailed:
                await ShowCheckErrorAsync();
                break;

            case UpdateInstallOutcome.DownloadRejected:
                await ShowLocalizedMessageAsync(KeyUpdateNotInstalledTitle, KeyUpdateRejectedMessage, DialogIcon.Error);
                break;

            case UpdateInstallOutcome.InstallerNotCompleted:
                await ShowLocalizedMessageAsync(KeyUpdateNotInstalledTitle, KeyUpdateInstallerNotCompletedMessage, DialogIcon.Warning);
                break;

            default:
                break;
        }
    }

    private async Task ShowLocalizedMessageAsync(string titleKey, string messageKey, DialogIcon icon)
    {
        string title = _localization.RetrieveString(titleKey);
        string message = _localization.RetrieveString(messageKey);

        await _dialogService.ShowMessageAsync(title, message, icon);
    }

    private async Task ShowCheckErrorAsync()
    {
        await ShowLocalizedMessageAsync(KeyUpdateErrorTitle, KeyUpdateCheckErrorMessage, DialogIcon.Error);
    }

    private async Task ShowUpToDateAsync()
    {
        IsUpdateAvailable = false;
        UpdateMessage = string.Empty;

        await ShowLocalizedMessageAsync(KeyUpdateNoUpdateTitle, KeyUpdateNoUpdateMessage, DialogIcon.Information);
    }

}
