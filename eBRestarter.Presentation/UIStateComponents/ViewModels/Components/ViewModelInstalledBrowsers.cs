using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using Microsoft.Extensions.Logging;
using eBRestarter.Application.Browsers.ObjectArchetypes.Enums;
using eBRestarter.Application.Browsers.Ports.Inbound;
using eBRestarter.Application.Browsers.UseCases;
using eBRestarter.Application.Common.Attributes;
using eBRestarter.Application.Common.ObjectArchetypes.Constants;
using eBRestarter.Application.Settings.Ports.Inbound;
using eBRestarter.Presentation.BehavioralComponents.Extensions;
using eBRestarter.Presentation.BehavioralComponents.Providers.Interfaces;
using eBRestarter.Presentation.BehavioralComponents.Services.Interfaces;
using eBRestarter.Domain.ValueObjects;
using eBRestarter.Application.Browsers.ObjectArchetypes.Models;

namespace eBRestarter.Presentation.UIStateComponents.ViewModels.Components;

/// <summary>
/// List of the supported browsers with install, download and selection actions; marks the browser the restarter uses.
/// </summary>
public sealed partial class ViewModelInstalledBrowsers : ObservableObject, IDisposable
{
    private static readonly TimeSpan RefreshInterval = TimeSpan.FromSeconds(2);

    private readonly IInboundPortBrowserCatalog _browserCatalog;
    private readonly IDialogService _dialogService;
    private readonly DownloadBrowserUseCase _downloadBrowserUseCase;
    private readonly ILocalizationProvider _localization;
    private readonly ILoggerFactory _loggerFactory;
    private readonly ILogger<ViewModelInstalledBrowsers> _logger;
    private readonly IInboundPortSettingsStore _settingsStore;
    private readonly IUiDispatcher _uiDispatcher;
    private readonly IUiTimer _refreshTimer;

    private volatile bool _disposed;
    private int _refreshInFlight;

    public ViewModelInstalledBrowsers(
        IInboundPortBrowserCatalog browserCatalog,
        IDialogService dialogService,
        DownloadBrowserUseCase downloadBrowserUseCase,
        ILocalizationProvider localization,
        ILoggerFactory loggerFactory,
        IInboundPortSettingsStore settingsStore,
        IUiDispatcher uiDispatcher)
    {
        _browserCatalog = browserCatalog;
        _dialogService = dialogService;
        _downloadBrowserUseCase = downloadBrowserUseCase;
        _localization = localization;
        _loggerFactory = loggerFactory;
        _logger = loggerFactory.CreateLogger<ViewModelInstalledBrowsers>();
        _settingsStore = settingsStore;
        _uiDispatcher = uiDispatcher;

        _refreshTimer = _uiDispatcher.CreateTimer(RefreshInterval);
        _refreshTimer.Tick += OnRefreshTimerTick;
        _settingsStore.Changed += OnSettingsChanged;

        LoadBrowsersSmartAsync().Forget(_logger, nameof(LoadBrowsersSmartAsync));
        _refreshTimer.Start();
    }

    public ObservableCollection<ViewModelBrowserItem> Browsers { get; } = [];

    /// <summary>
    /// Name of the installed browser the restarter uses; empty while none is chosen.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasBrowserInUse))]
    public partial string BrowserInUseName { get; set; } = string.Empty;

    public bool HasBrowserInUse => !string.IsNullOrEmpty(BrowserInUseName);

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _refreshTimer.Stop();
        _refreshTimer.Tick -= OnRefreshTimerTick;
        _settingsStore.Changed -= OnSettingsChanged;
    }

    /// <summary>Updates existing entries in place so that running downloads keep their state.</summary>
    public async Task LoadBrowsersSmartAsync()
    {
        IReadOnlyList<BrowserInfo> freshBrowserInfos = await _browserCatalog.FindBrowsersAsync();

        foreach (BrowserInfo browserInfo in freshBrowserInfos)
        {
            ViewModelBrowserItem? existingItem = Browsers.FirstOrDefault(item => item.BrowserType == browserInfo.Type);

            if (existingItem is not null)
            {
                existingItem.Update(browserInfo);
                continue;
            }

            Browsers.Add(new ViewModelBrowserItem(
                browserInfo,
                _downloadBrowserUseCase,
                _browserCatalog,
                _dialogService,
                _localization,
                _loggerFactory.CreateLogger<ViewModelBrowserItem>()));
        }

        MarkSelectedBrowser(_settingsStore.Current.Browser.Selected);
    }

    /// <summary>
    /// Marks the entry whose type name matches the stored selection, for example "Chrome".
    /// </summary>
    private void MarkSelectedBrowser(string selectedBrowser)
    {
        foreach (ViewModelBrowserItem browser in Browsers)
        {
            browser.IsSelected = string.Equals(browser.BrowserType.ToString(), selectedBrowser, StringComparison.OrdinalIgnoreCase);
        }

        ViewModelBrowserItem? browserInUse = Browsers.FirstOrDefault(browser => browser.IsInUse);
        BrowserInUseName = browserInUse?.HeaderTitleBrowser ?? string.Empty;
    }

    private void OnSettingsChanged(object? sender, AppConfig config)
    {
        if (_disposed)
        {
            return;
        }

        // Read the latest settings on the UI thread: two changes on different threads can raise their events in the
        // opposite order, so the snapshot of this event may already be outdated.
        _uiDispatcher.TryEnqueue(() => MarkSelectedBrowser(_settingsStore.Current.Browser.Selected));
    }

    [ExceptionBoundary(ExceptionBoundaryKind.ThreadRoot, Justification = "Async void timer tick boundary for refreshing installed browsers.")]
    private async void OnRefreshTimerTick(object? sender, EventArgs eventArgs)
    {
        if (_disposed || Interlocked.Exchange(ref _refreshInFlight, 1) == 1)
        {
            return;
        }

        try
        {
            await LoadBrowsersSmartAsync();
        }
        catch (Exception exception)
        {
            LogLoadBrowsersFailed(exception);
        }
        finally
        {
            Volatile.Write(ref _refreshInFlight, 0);
        }
    }

    [LoggerMessage(
        EventId = LogEventIds.Browser.BrowserProfileDiscoveryFailed,
        Level = LogLevel.Error,
        Message = "Loading the installed browser list failed.")]
    private partial void LogLoadBrowsersFailed(Exception exception);
}
