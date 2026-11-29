using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;
using eBRestarter.Core.Application.Common.Attributes;
using eBRestarter.Core.Application.Common.ObjectArchetypes.Constants;
using eBRestarter.Core.Application.Update.UseCases;
using eBRestarter.Presentation.BehavioralComponents.Providers.Interfaces;
using eBRestarter.Presentation.BehavioralComponents.Services.Interfaces;
using eBRestarter.Presentation.ObjectArchetypes.Enums;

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
    private const string KeyUpdateNoUpdateMessage = "Options_UpdateNoUpdate_Message";
    private const string KeyUpdateNoUpdateTitle = "Options_UpdateNoUpdate_Title";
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
            var response = await _manageApplicationUpdatesUseCase.CheckForUpdatesAsync();

            if (response.IsUpdateAvailable)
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
                IsUpdateAvailable = false;
                UpdateMessage = string.Empty;

                await _dialogService.ShowMessageAsync(
                    _localization.RetrieveString(KeyUpdateNoUpdateTitle),
                    _localization.RetrieveString(KeyUpdateNoUpdateMessage),
                    DialogIcon.Information);
            }
        }
        catch (Exception exception)
        {
            _logger.LogError(LogEventIds.Update.UpdateCheckFailed, exception, "Checking for application updates failed.");

            await _dialogService.ShowMessageAsync(
                _localization.RetrieveString(KeyUpdateErrorTitle),
                _localization.RetrieveString(KeyUpdateCheckErrorMessage),
                DialogIcon.Error);
        }
        finally
        {
            IsCheckingForUpdates = false;
        }
    }

    [RelayCommand]
    private Task PerformUpdateAsync() => PerformUpdateCoreAsync();

    private bool CanCheckForUpdates() => !IsCheckingForUpdates;

    [ExceptionBoundary(ExceptionBoundaryKind.ThreadRoot, Justification = "UI execution boundary for application update installation.")]
    private async Task PerformUpdateCoreAsync()
    {
        IsCheckingForUpdates = true;

        try
        {
            await _manageApplicationUpdatesUseCase.PerformUpdateAsync();
        }
        catch (Exception exception)
        {
            _logger.LogError(LogEventIds.Update.UpdateDownloaded, exception, "Performing the application update failed.");

            await _dialogService.ShowMessageAsync(
                _localization.RetrieveString(KeyUpdateFailedTitle),
                _localization.RetrieveString(KeyUpdateFailedMessage),
                DialogIcon.Error);
        }
        finally
        {
            IsCheckingForUpdates = false;
        }
    }
}
