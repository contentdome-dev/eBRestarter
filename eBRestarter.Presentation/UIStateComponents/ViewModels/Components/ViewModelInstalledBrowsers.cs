using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using Microsoft.Extensions.Logging;
using eBRestarter.Core.Application.Browsers.ObjectArchetypes.Enums;
using eBRestarter.Core.Application.Browsers.Ports.Inbound;
using eBRestarter.Core.Application.Browsers.UseCases;
using eBRestarter.Core.Application.Common.Attributes;
using eBRestarter.Core.Application.Common.ObjectArchetypes.Constants;
using eBRestarter.Presentation.BehavioralComponents.Extensions;
using eBRestarter.Presentation.BehavioralComponents.Providers.Interfaces;
using eBRestarter.Presentation.BehavioralComponents.Services.Interfaces;

namespace eBRestarter.Presentation.UIStateComponents.ViewModels.Components;

/// <summary>
/// List of the supported browsers with install, download and selection actions.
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
        IUiDispatcher uiDispatcher)
    {
        _browserCatalog = browserCatalog;
        _dialogService = dialogService;
        _downloadBrowserUseCase = downloadBrowserUseCase;
        _localization = localization;
        _loggerFactory = loggerFactory;
        _logger = loggerFactory.CreateLogger<ViewModelInstalledBrowsers>();
        _uiDispatcher = uiDispatcher;

        _refreshTimer = _uiDispatcher.CreateTimer(RefreshInterval);
        _refreshTimer.Tick += OnRefreshTimerTick;

        LoadBrowsersSmartAsync().Forget(_logger, nameof(LoadBrowsersSmartAsync));
        _refreshTimer.Start();
    }

    public ObservableCollection<ViewModelBrowserItem> Browsers { get; } = [];

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _refreshTimer.Stop();
        _refreshTimer.Tick -= OnRefreshTimerTick;
    }

    /// <summary>Updates existing entries in place so that running downloads keep their state.</summary>
    public async Task LoadBrowsersSmartAsync()
    {
        var freshBrowserInfos = await _browserCatalog.FindBrowsersAsync();

        foreach (var browserInfo in freshBrowserInfos)
        {
            var existingItem = Browsers.FirstOrDefault(item => item.BrowserType == browserInfo.Type);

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
