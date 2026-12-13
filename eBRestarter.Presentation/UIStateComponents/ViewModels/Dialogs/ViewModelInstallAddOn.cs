using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using Microsoft.Extensions.Logging;
using eBRestarter.Application.Browsers.ObjectArchetypes.Enums;
using eBRestarter.Application.Browsers.Ports.Inbound;
using eBRestarter.Application.Common.Attributes;
using eBRestarter.Application.Common.ObjectArchetypes.Constants;
using eBRestarter.Presentation.BehavioralComponents.Providers.Interfaces;
using eBRestarter.Presentation.BehavioralComponents.Services.Interfaces;
using eBRestarter.Presentation.UIStateComponents.ViewModels.Components;

namespace eBRestarter.Presentation.UIStateComponents.ViewModels.Dialogs;

/// <summary>
/// Add-on installation dialog: one status entry per supported browser, refreshed periodically.
/// </summary>
public sealed partial class ViewModelInstallAddOn : ObservableObject, IDisposable
{
    private static readonly TimeSpan RefreshInterval = TimeSpan.FromSeconds(2);

    private static readonly BrowserType[] SupportedBrowsers =
        [BrowserType.Brave, BrowserType.Chrome, BrowserType.Edge, BrowserType.Firefox, BrowserType.Vivaldi];

    private readonly ILogger<ViewModelInstallAddOn> _logger;
    private readonly IUiTimer _timer;

    private volatile bool _disposed;
    private int _refreshInFlight;

    public ViewModelInstallAddOn(
        IInboundPortBrowserCatalog browserCatalog,
        ILocalizationProvider localization,
        ILoggerFactory loggerFactory,
        IUiDispatcher uiDispatcher)
    {
        _logger = loggerFactory.CreateLogger<ViewModelInstallAddOn>();
        ILogger<ViewModelBrowserAddonStatus> statusLogger = loggerFactory.CreateLogger<ViewModelBrowserAddonStatus>();

        foreach (BrowserType browserType in SupportedBrowsers)
        {
            Browsers.Add(new ViewModelBrowserAddonStatus(browserType, browserCatalog, localization, statusLogger, uiDispatcher));
        }

        _timer = uiDispatcher.CreateTimer(RefreshInterval);
        _timer.Tick += OnRefreshTimerTick;
        _timer.Start();
    }

    public ObservableCollection<ViewModelBrowserAddonStatus> Browsers { get; } = [];

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _timer.Stop();
        _timer.Tick -= OnRefreshTimerTick;
    }

    [ExceptionBoundary(ExceptionBoundaryKind.AggregationPoint, Justification = "Aggregation point for Task.WhenAll browser add-on probes.")]
    private async void OnRefreshTimerTick(object? sender, EventArgs eventArgs)
    {
        if (_disposed || Interlocked.Exchange(ref _refreshInFlight, 1) == 1)
        {
            return;
        }

        List<Task> pendingRefreshes = [];
        foreach (ViewModelBrowserAddonStatus status in Browsers)
        {
            pendingRefreshes.Add(status.RefreshStatusAsync());
        }

        try
        {
            await Task.WhenAll(pendingRefreshes);
        }
        catch (Exception)
        {
            foreach (Task task in pendingRefreshes)
            {
                AggregateException? taskException = task.Exception;
                if (taskException is null)
                {
                    continue;
                }

                foreach (Exception failure in taskException.Flatten().InnerExceptions)
                {
                    LogAddonStatusRefreshFailed(failure);
                }
            }
        }
        finally
        {
            Volatile.Write(ref _refreshInFlight, 0);
        }
    }

    [LoggerMessage(
        EventId = LogEventIds.Browser.BrowserProfileDiscoveryFailed,
        Level = LogLevel.Error,
        Message = "Refreshing the add-on status of one browser failed.")]
    private partial void LogAddonStatusRefreshFailed(Exception exception);
}
