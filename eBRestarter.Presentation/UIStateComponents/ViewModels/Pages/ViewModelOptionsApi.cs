using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using eBRestarter.Application.Api.Ports.Inbound;
using eBRestarter.Application.Settings.Ports.Inbound;
using eBRestarter.Domain.ValueObjects;
using eBRestarter.Presentation.BehavioralComponents.Providers.Interfaces;
using eBRestarter.Presentation.BehavioralComponents.Services.Interfaces;
using eBRestarter.Presentation.ObjectArchetypes.Enums;

namespace eBRestarter.Presentation.UIStateComponents.ViewModels.Pages;

/// <summary>
/// API access: whether the eBesucher API is connected, and connecting or disconnecting it.
/// </summary>
public sealed partial class ViewModelOptionsApi : ObservableObject, IDisposable
{
    private const string ConnectedKey = "Options_ApiConnected";
    private const string NotConnectedKey = "Options_ApiNotConnected";
    private const string RemoveCredentialsMessageKey = "Options_RemoveCreds_Message";
    private const string RemoveCredentialsTitleKey = "Options_RemoveCreds_Title";

    private readonly IInboundPortEVisitorAccountService _accountService;
    private readonly IDialogService _dialogService;
    private readonly ILocalizationProvider _localization;
    private readonly IInboundPortSettingsStore _settingsStore;
    private readonly IUiDispatcher _uiDispatcher;

    private volatile bool _disposed;

    public ViewModelOptionsApi(
        IInboundPortEVisitorAccountService accountService,
        IDialogService dialogService,
        ILocalizationProvider localization,
        IInboundPortSettingsStore settingsStore,
        IUiDispatcher uiDispatcher)
    {
        _accountService = accountService;
        _dialogService = dialogService;
        _localization = localization;
        _settingsStore = settingsStore;
        _uiDispatcher = uiDispatcher;

        IsConnected = _settingsStore.Current.Settings.HasApiCredentials;

        _settingsStore.Changed += OnSettingsChanged;
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ConnectionLabel))]
    [NotifyPropertyChangedFor(nameof(ConnectionSeverity))]
    public partial bool IsConnected { get; set; }

    public string ConnectionLabel
    {
        get { return _localization.RetrieveString(IsConnected ? ConnectedKey : NotConnectedKey); }
    }

    public NoticeSeverity ConnectionSeverity
    {
        get { return IsConnected ? NoticeSeverity.Success : NoticeSeverity.Informational; }
    }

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
    private async Task ShowActivateApiDialogAsync()
    {
        await _dialogService.ShowActivateApiDialogAsync();
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;

        _settingsStore.Changed -= OnSettingsChanged;
    }

    private void OnSettingsChanged(object? sender, AppConfig config)
    {
        if (_disposed)
        {
            return;
        }

        // Read the latest settings on the UI thread: two changes on different threads can raise their events in the
        // opposite order, so the snapshot of this event may already be outdated.
        _uiDispatcher.TryEnqueue(() => IsConnected = _settingsStore.Current.Settings.HasApiCredentials);
    }
}
