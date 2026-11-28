using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using eBRestarter.Core.Application.Browsers.UseCases;
using eBRestarter.Presentation.BehavioralComponents.Providers.Interfaces;
using eBRestarter.Presentation.BehavioralComponents.Services.Interfaces;
using eBRestarter.Presentation.ObjectArchetypes.Enums;

namespace eBRestarter.Presentation.UIStateComponents.ViewModels.Dialogs;

/// <summary>
/// Edge "startup boost" keeps Edge processes alive in the background, which interferes with the restarter.
/// </summary>
public sealed partial class ViewModelTurnOffEdgeStartupBoost : ObservableObject
{
    private const string BrowserNotInstalledKey = "Browser_NotInstalled";
    private const string EdgeStartupBoostSettingsUrl = "edge://settings/?search=Startup-Boost";
    private const string CopyMessageKey = "StartupBoostDialog_CopyMessage";
    private const string ErrorMessageKey = "StartupBoostDialog_ErrorMessage";
    private const string ErrorTitleKey = "StartupBoostDialog_ErrorTitle";
    private const string SuccessMessageKey = "StartupBoostDialog_SuccessMessage";
    private const string SuccessStatusActivatedKey = "StartupBoostDialog_SuccessStatus_Activated";
    private const string SuccessTitleKey = "StartupBoostDialog_SuccessTitle";
    private const string TitleKey = "StartupBoostDialog.Title";

    private readonly IClipboardService _clipboard;
    private readonly IDialogService _dialogService;
    private readonly ILocalizationProvider _localization;
    private readonly ToggleEdgeStartupBoostUseCase _toggleEdgeStartupBoostUseCase;

    private bool _isRevertingState;

    public ViewModelTurnOffEdgeStartupBoost(
        IClipboardService clipboard,
        IDialogService dialogService,
        ILocalizationProvider localization,
        ToggleEdgeStartupBoostUseCase toggleEdgeStartupBoostUseCase)
    {
        _clipboard = clipboard;
        _dialogService = dialogService;
        _localization = localization;
        _toggleEdgeStartupBoostUseCase = toggleEdgeStartupBoostUseCase;

        IsAdministrator = _toggleEdgeStartupBoostUseCase.IsUserAdministrator();

        _isRevertingState = true;
        IsStartupBoostEnabled = _toggleEdgeStartupBoostUseCase.IsEnabled();
        _isRevertingState = false;
    }

    [ObservableProperty] public partial string InfoBarMessage { get; set; } = string.Empty;
    [ObservableProperty] public partial NoticeSeverity InfoBarSeverity { get; set; } = NoticeSeverity.Informational;
    [ObservableProperty] public partial string InfoBarTitle { get; set; } = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsNotAdministrator))]
    public partial bool IsAdministrator { get; set; }

    [ObservableProperty] public partial bool IsInfoBarOpen { get; set; }
    [ObservableProperty] public partial bool IsStartupBoostEnabled { get; set; }

    public bool IsNotAdministrator => !IsAdministrator;

    partial void OnIsStartupBoostEnabledChanged(bool value)
    {
        if (_isRevertingState)
        {
            return;
        }

        IsInfoBarOpen = false;
        var response = _toggleEdgeStartupBoostUseCase.Toggle(value);

        if (response.Success)
        {
            InfoBarTitle = _localization.RetrieveString(SuccessTitleKey);
            InfoBarMessage = _localization.RetrieveString(response.NewState ? SuccessStatusActivatedKey : SuccessMessageKey);
            InfoBarSeverity = NoticeSeverity.Success;
        }
        else
        {
            _isRevertingState = true;
            IsStartupBoostEnabled = response.NewState;
            _isRevertingState = false;

            InfoBarTitle = _localization.RetrieveString(ErrorTitleKey);
            InfoBarMessage = _localization.RetrieveString(ErrorMessageKey);
            InfoBarSeverity = NoticeSeverity.Error;
        }

        IsInfoBarOpen = true;
    }

    [RelayCommand]
    private async Task CopyAndOpenEdgeAsync()
    {
        string dialogTitle = _localization.RetrieveString(TitleKey);

        if (_toggleEdgeStartupBoostUseCase.IsEdgeInstalled())
        {
            _clipboard.SetText(EdgeStartupBoostSettingsUrl);
            await _dialogService.ShowMessageAsync(dialogTitle, _localization.RetrieveString(CopyMessageKey), DialogIcon.Information);
        }
        else
        {
            await _dialogService.ShowMessageAsync(dialogTitle, _localization.RetrieveString(BrowserNotInstalledKey), DialogIcon.Error);
        }
    }
}
