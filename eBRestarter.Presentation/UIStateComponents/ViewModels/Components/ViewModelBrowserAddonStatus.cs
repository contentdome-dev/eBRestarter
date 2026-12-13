using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;
using eBRestarter.Application.Browsers.ObjectArchetypes.DTOs;
using eBRestarter.Application.Browsers.ObjectArchetypes.Enums;
using eBRestarter.Application.Browsers.Ports.Inbound;
using eBRestarter.Application.Common.Attributes;
using eBRestarter.Application.Common.ObjectArchetypes.Constants;
using eBRestarter.Presentation.BehavioralComponents.Extensions;
using eBRestarter.Presentation.BehavioralComponents.Providers.Interfaces;
using eBRestarter.Presentation.BehavioralComponents.Services.Interfaces;
using eBRestarter.Application.Browsers.ObjectArchetypes.Models;

namespace eBRestarter.Presentation.UIStateComponents.ViewModels.Components;

/// <summary>
/// Installation state of one browser and of the eBesucher add-on in its eBRestarter profile.
/// </summary>
public sealed partial class ViewModelBrowserAddonStatus : ObservableObject
{
    private const string AddonPlaceholderDash = "-";
    private const string AddonStatusColorExtensionInstalledHex = "#7ED422";
    private const string AddonStatusColorExtensionNotInstalledHex = "#E40E87";
    private const string AddonStatusIconDefault = "?";
    private const string AddonStatusIconEmpty = "";
    private const string AddonStatusIconExtensionInstalled = "✓";
    private const string AddonStatusIconExtensionNotInstalled = "✗";
    private const string InstallStatusColorBrowserInstalledHex = "#2e7d32";
    private const string InstallStatusColorBrowserNotInstalledHex = "#BA224D";
    private const string KeyAddonBrowserInstalled = "Addon_BrowserInstalled";
    private const string KeyAddonBrowserNotInstalled = "Addon_BrowserNotInstalled";
    private const string KeyAddonBtnBrowserMissing = "Addon_BtnBrowserMissing";
    private const string KeyAddonBtnInstall = "Addon_BtnInstall";
    private const string KeyAddonBtnManage = "Addon_BtnManage";
    private const string KeyAddonExtensionInstalled = "Addon_ExtensionInstalled";
    private const string KeyAddonExtensionNotInstalled = "Addon_ExtensionNotInstalled";
    private const string KeyAddonLoading = "Addon_Loading";
    private const string KeyAddonStatusChecking = "Addon_StatusChecking";
    // Readable on the light and the dark theme: the badge carries white text, the icon sits on the card.
    private const string NeutralBadgeHex = "#6E6E6E";
    private const string NeutralIconHex = "#8A8A8A";

    private readonly BrowserType _browserType;
    private readonly IInboundPortBrowserCatalog _browserCatalog;
    private readonly ILocalizationProvider _localization;
    private readonly ILogger<ViewModelBrowserAddonStatus> _logger;
    private readonly IUiDispatcher _uiDispatcher;

    public ViewModelBrowserAddonStatus(
        BrowserType browserType,
        IInboundPortBrowserCatalog browserCatalog,
        ILocalizationProvider localization,
        ILogger<ViewModelBrowserAddonStatus> logger,
        IUiDispatcher uiDispatcher)
    {
        _browserType = browserType;
        _browserCatalog = browserCatalog;
        _localization = localization;
        _logger = logger;
        _uiDispatcher = uiDispatcher;

        BrowserInfo description = _browserCatalog.Describe(browserType);
        BrowserName = description.Name;
        IconPath = description.IconPath;
        AddonStatusColor = NeutralIconHex;
        AddonStatusIcon = AddonStatusIconDefault;
        InstallStatusColor = NeutralBadgeHex;
        AddonStatusText = _localization.RetrieveString(KeyAddonStatusChecking);
        InstallStatusText = _localization.RetrieveString(KeyAddonStatusChecking);
        ButtonText = _localization.RetrieveString(KeyAddonLoading);

        RefreshStatusAsync().Forget(_logger, nameof(RefreshStatusAsync));
    }

    [ObservableProperty] public partial string AddonStatusColor { get; set; }
    [ObservableProperty] public partial string AddonStatusIcon { get; set; }
    [ObservableProperty] public partial string AddonStatusText { get; set; }
    [ObservableProperty] public partial string BrowserName { get; set; }
    [ObservableProperty] public partial string ButtonText { get; set; }
    [ObservableProperty] public partial string IconPath { get; set; }
    [ObservableProperty] public partial string InstallStatusColor { get; set; }
    [ObservableProperty] public partial string InstallStatusText { get; set; }
    [ObservableProperty] public partial bool IsButtonEnabled { get; set; }

    [RelayCommand]
    private void OpenStore()
    {
        if (!_browserCatalog.OpenAddonStore(_browserType))
        {
            LogOpenAddonStoreFailed(_browserType);
        }
    }

    [ExceptionBoundary(ExceptionBoundaryKind.ThreadRoot, Justification = "Background probe boundary for refreshing individual browser add-on installation status.")]
    public async Task RefreshStatusAsync()
    {
        BrowserAddonState state;

        try
        {
            state = await Task.Run(() => _browserCatalog.RetrieveAddonState(_browserType)).ConfigureAwait(false);
        }
        catch (Exception exception)
        {
            if (_logger.IsEnabled(LogLevel.Debug))
            {
                LogAddonStatusProbeFailed(exception, _browserType);
            }

            return;
        }

        _uiDispatcher.TryEnqueue(() => ApplyState(state));
    }

    private void ApplyState(BrowserAddonState state)
    {
        if (!state.IsBrowserInstalled)
        {
            InstallStatusText = string.Format(CultureInfo.CurrentCulture, _localization.RetrieveString(KeyAddonBrowserNotInstalled), BrowserName);
            InstallStatusColor = InstallStatusColorBrowserNotInstalledHex;
            AddonStatusText = AddonPlaceholderDash;
            AddonStatusIcon = AddonStatusIconEmpty;
            IsButtonEnabled = false;
            ButtonText = _localization.RetrieveString(KeyAddonBtnBrowserMissing);
            return;
        }

        InstallStatusText = string.Format(CultureInfo.CurrentCulture, _localization.RetrieveString(KeyAddonBrowserInstalled), BrowserName);
        InstallStatusColor = InstallStatusColorBrowserInstalledHex;
        IsButtonEnabled = true;

        if (state.IsAddonInstalled)
        {
            AddonStatusText = _localization.RetrieveString(KeyAddonExtensionInstalled);
            AddonStatusIcon = AddonStatusIconExtensionInstalled;
            AddonStatusColor = AddonStatusColorExtensionInstalledHex;
            ButtonText = _localization.RetrieveString(KeyAddonBtnManage);
        }
        else
        {
            AddonStatusText = _localization.RetrieveString(KeyAddonExtensionNotInstalled);
            AddonStatusIcon = AddonStatusIconExtensionNotInstalled;
            AddonStatusColor = AddonStatusColorExtensionNotInstalledHex;
            ButtonText = _localization.RetrieveString(KeyAddonBtnInstall);
        }
    }

    [LoggerMessage(
        EventId = LogEventIds.Browser.BrowserStartFailed,
        Level = LogLevel.Warning,
        Message = "Could not open the extension store for {BrowserType}; the browser did not start.")]
    private partial void LogOpenAddonStoreFailed(BrowserType browserType);

    [LoggerMessage(
        EventId = LogEventIds.Browser.BrowserProfileDiscoveryFailed,
        Level = LogLevel.Debug,
        Message = "Probing add-on status for {BrowserType} failed.",
        SkipEnabledCheck = true)]
    private partial void LogAddonStatusProbeFailed(Exception exception, BrowserType browserType);
}
