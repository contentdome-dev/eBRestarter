using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;
using eBRestarter.Application.Api.ObjectArchetypes.Enums;
using eBRestarter.Application.Api.Ports.Inbound;
using eBRestarter.Application.Common.ObjectArchetypes.Constants;
using eBRestarter.Presentation.BehavioralComponents.Providers.Interfaces;
using eBRestarter.Application.Api.ObjectArchetypes.DTOs;

namespace eBRestarter.Presentation.UIStateComponents.ViewModels.Dialogs;

/// <summary>
/// Dialog for entering and verifying the eBesucher API credentials.
/// </summary>
public sealed partial class ViewModelActivateApi : ObservableObject
{
    private const string HexColorError = "#E40E87";
    private const string HexColorSuccess = "#7ED422";
    private const string KeyChecking = "ActivateApi_Checking";
    private const string KeyConnectionFailed = "ActivateApi_ConnectionFailed";
    private const string KeyInvalidCredentials = "ActivateApi_InvalidCredentials";
    private const string KeySaveError = "ActivateApi_SaveError";
    private const string KeySuccess = "ActivateApi_Success";
    private const string TransparentColor = "Transparent";

    private readonly IInboundPortEVisitorAccountService _accountService;
    private readonly ILocalizationProvider _localization;
    private readonly ILogger<ViewModelActivateApi> _logger;

    public ViewModelActivateApi(
        IInboundPortEVisitorAccountService accountService,
        ILocalizationProvider localization,
        ILogger<ViewModelActivateApi> logger)
    {
        _accountService = accountService;
        _localization = localization;
        _logger = logger;

        ApiCredentials? credentials = _accountService.Credentials;
        Username = credentials?.Username ?? string.Empty;
        ApiKey = credentials?.ApiKey ?? string.Empty;
    }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SubmitCommand))]
    public partial string ApiKey { get; set; } = string.Empty;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SubmitCommand))]
    public partial bool IsBusy { get; set; }

    [ObservableProperty] public partial string StatusColor { get; set; } = TransparentColor;

    [ObservableProperty] public partial string StatusMessage { get; set; } = string.Empty;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SubmitCommand))]
    public partial string Username { get; set; } = string.Empty;

    private bool CanSubmit => !string.IsNullOrWhiteSpace(Username) && !string.IsNullOrWhiteSpace(ApiKey) && !IsBusy;

    [RelayCommand(CanExecute = nameof(CanSubmit))]
    private async Task SubmitAsync()
    {
        IsBusy = true;
        StatusMessage = _localization.RetrieveString(KeyChecking);

        try
        {
            ApiCredentialsCheck check = await _accountService.ActivateAsync(Username, ApiKey);

            switch (check)
            {
                case ApiCredentialsCheck.Valid:
                    ShowStatus(KeySuccess, HexColorSuccess);
                    break;
                case ApiCredentialsCheck.InvalidCredentials:
                    ShowStatus(KeyInvalidCredentials, HexColorError);
                    break;
                default:
                    ShowStatus(KeyConnectionFailed, HexColorError);
                    break;
            }
        }
        catch (InvalidOperationException exception)
        {
            LogApiCredentialsSaveFailed(exception);
            ShowStatus(KeySaveError, HexColorError);
        }
        finally
        {
            IsBusy = false;
        }
    }

    private void ShowStatus(string messageKey, string color)
    {
        StatusMessage = _localization.RetrieveString(messageKey);
        StatusColor = color;
    }

    [LoggerMessage(
        EventId = LogEventIds.Configuration.ApiKeyEncryptionFailed,
        Level = LogLevel.Error,
        Message = "Saving the API credentials failed; the configuration was not written.")]
    private partial void LogApiCredentialsSaveFailed(Exception exception);
}
