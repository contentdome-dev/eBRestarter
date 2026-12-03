using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;
using eBRestarter.Core.Application.Api.ObjectArchetypes.Enums;
using eBRestarter.Core.Application.Api.Ports.Inbound;
using eBRestarter.Core.Application.Common.ObjectArchetypes.Constants;
using eBRestarter.Presentation.BehavioralComponents.Providers.Interfaces;

namespace eBRestarter.Presentation.UIStateComponents.ViewModels.Dialogs;

/// <summary>
/// Dialog for entering (or importing) and verifying the eBesucher API credentials.
/// </summary>
public sealed partial class ViewModelActivateApi : ObservableObject
{
    private const string HexColorError = "#E40E87";
    private const string HexColorSuccess = "#7ED422";
    private const string KeyChecking = "ActivateApi_Checking";
    private const string KeyConnectionFailed = "ActivateApi_ConnectionFailed";
    private const string KeyFileNotFound = "ActivateApi_FileNotFound";
    private const string KeyImportError = "ActivateApi_ImportError";
    private const string KeyImportSuccess = "ActivateApi_ImportSuccess";
    private const string KeyInvalidCredentials = "ActivateApi_InvalidCredentials";
    private const string KeySaveError = "ActivateApi_SaveError";
    private const string KeySuccess = "ActivateApi_Success";
    private const string SystemColorSuccessBrush = "{ThemeResource SystemFillColorSuccessBrush}";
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

        var credentials = _accountService.Credentials;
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

    /// <summary>Imports the credentials file of eBRestarter 1.x.</summary>
    public void ImportLegacyFile(string filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath))
        {
            ShowStatus(KeyFileNotFound, HexColorError);
            return;
        }

        try
        {
            var credentials = _accountService.ReadLegacyCredentialsFile(filePath);
            Username = credentials.Username;
            ApiKey = credentials.ApiKey;
            ShowStatus(KeyImportSuccess, SystemColorSuccessBrush);
        }
        catch (Exception exception) when (exception is FileNotFoundException or DirectoryNotFoundException)
        {
            ShowStatus(KeyFileNotFound, HexColorError);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            _logger.LogWarning(LogEventIds.Configuration.CredentialStoreLegacyImportFailed, exception, "Importing credentials from the legacy file failed.");
            Username = string.Empty;
            ApiKey = string.Empty;
            ShowStatus(KeyImportError, HexColorError);
        }
    }

    [RelayCommand(CanExecute = nameof(CanSubmit))]
    private async Task SubmitAsync()
    {
        IsBusy = true;
        StatusMessage = _localization.RetrieveString(KeyChecking);

        try
        {
            var check = await _accountService.ActivateAsync(Username, ApiKey);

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
            _logger.LogError(LogEventIds.Configuration.ApiKeyEncryptionFailed, exception, "Saving the API credentials failed; the configuration was not written.");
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
}
