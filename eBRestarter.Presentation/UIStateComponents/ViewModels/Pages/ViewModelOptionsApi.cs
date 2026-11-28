using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using eBRestarter.Core.Application.Api.Ports.Inbound;
using eBRestarter.Presentation.BehavioralComponents.Providers.Interfaces;
using eBRestarter.Presentation.BehavioralComponents.Services.Interfaces;
using eBRestarter.Presentation.ObjectArchetypes.Enums;

namespace eBRestarter.Presentation.UIStateComponents.ViewModels.Pages;

public sealed partial class ViewModelOptionsApi(
    IInboundPortEVisitorAccountService accountService,
    IDialogService dialogService,
    ILocalizationProvider localization) : ObservableObject
{
    private const string RemoveCredentialsMessageKey = "Options_RemoveCreds_Message";
    private const string RemoveCredentialsTitleKey = "Options_RemoveCreds_Title";

    private readonly IInboundPortEVisitorAccountService _accountService = accountService;
    private readonly IDialogService _dialogService = dialogService;
    private readonly ILocalizationProvider _localization = localization;

    [RelayCommand]
    private async Task RemoveApiCredentialsAsync()
    {
        _accountService.RemoveCredentials();

        await _dialogService.ShowMessageAsync(
            _localization.RetrieveString(RemoveCredentialsTitleKey),
            _localization.RetrieveString(RemoveCredentialsMessageKey),
            DialogIcon.Success);
    }

    [RelayCommand]
    private Task ShowActivateApiDialogAsync() => _dialogService.ShowActivateApiDialogAsync();
}
