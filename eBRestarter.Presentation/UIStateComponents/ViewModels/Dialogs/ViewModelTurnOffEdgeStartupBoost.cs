using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using eBRestarter.Application.Browsers.ObjectArchetypes.DTOs;
using eBRestarter.Application.Browsers.UseCases;
using eBRestarter.Presentation.BehavioralComponents.Providers.Interfaces;
using eBRestarter.Presentation.BehavioralComponents.Services.Interfaces;
using eBRestarter.Presentation.ObjectArchetypes.Enums;
using System.Globalization;

namespace eBRestarter.Presentation.UIStateComponents.ViewModels.Dialogs;

/// <summary>
/// Edge "startup boost" keeps Edge processes alive in the background, which interferes with the restarter.
/// </summary>
public sealed partial class ViewModelTurnOffEdgeStartupBoost : ObservableObject
{
    private const string BrowserNotInstalledKey = "Addon_BrowserNotInstalled";
    private const string EdgeDisplayName = "Microsoft Edge";
    private const string EdgeStartupBoostSettingsUrl = "edge://settings/?search=Startup-Boost";
    private const string CopyFailedKey = "General_CopyFailed";
    private const string CopyMessageKey = "StartupBoostDialog_CopyMessage";
    private const string ErrorMessageKey = "StartupBoostDialog_ErrorMessage";
    private const string ErrorTitleKey = "StartupBoostDialog_ErrorTitle";
    private const string SuccessMessageKey = "StartupBoostDialog_SuccessMessage";
    private const string SuccessStatusActivatedKey = "StartupBoostDialog_SuccessStatus_Activated";
    private const string SuccessTitleKey = "StartupBoostDialog_SuccessTitle";

    private readonly IClipboardService _clipboard;
    private readonly ILocalizationProvider _localization;
    private readonly ToggleEdgeStartupBoostUseCase _toggleEdgeStartupBoostUseCase;

    private bool _isRevertingState;

    public ViewModelTurnOffEdgeStartupBoost(
        IClipboardService clipboard,
        ILocalizationProvider localization,
        ToggleEdgeStartupBoostUseCase toggleEdgeStartupBoostUseCase)
    {
        _clipboard = clipboard;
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

    public bool IsNotAdministrator
    {
        get { return IsAdministrator is false; }
    }

    partial void OnIsStartupBoostEnabledChanged(bool value)
    {
        if (_isRevertingState)
        {
            return;
        }

        IsInfoBarOpen = false;

        ToggleEdgeStartupBoostResponse response = _toggleEdgeStartupBoostUseCase.Toggle(value);

        if (response.Success)
        {
            string messageKey = response.NewState ? SuccessStatusActivatedKey : SuccessMessageKey;

            ShowInfoBar(NoticeSeverity.Success, SuccessTitleKey, _localization.RetrieveString(messageKey));
        }
        else
        {
            _isRevertingState = true;
            IsStartupBoostEnabled = response.NewState;
            _isRevertingState = false;

            ShowInfoBar(NoticeSeverity.Error, ErrorTitleKey, _localization.RetrieveString(ErrorMessageKey));
        }
    }

    [RelayCommand]
    private void CopyLink()
    {
        if (_toggleEdgeStartupBoostUseCase.IsEdgeInstalled())
        {
            if (_clipboard.TrySetText(EdgeStartupBoostSettingsUrl))
            {
                ShowInfoBar(NoticeSeverity.Success, SuccessTitleKey, _localization.RetrieveString(CopyMessageKey));
            }
            else
            {
                ShowInfoBar(NoticeSeverity.Error, ErrorTitleKey, _localization.RetrieveString(CopyFailedKey));
            }
        }
        else
        {
            string message = string.Format(CultureInfo.CurrentCulture, _localization.RetrieveString(BrowserNotInstalledKey), EdgeDisplayName);

            ShowInfoBar(NoticeSeverity.Error, ErrorTitleKey, message);
        }
    }

    private void ShowInfoBar(NoticeSeverity severity, string titleKey, string message)
    {
        InfoBarTitle = _localization.RetrieveString(titleKey);
        InfoBarMessage = message;
        InfoBarSeverity = severity;
        IsInfoBarOpen = true;
    }
}
