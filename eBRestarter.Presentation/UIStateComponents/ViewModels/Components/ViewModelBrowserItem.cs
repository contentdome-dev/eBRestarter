using System;
using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

using Microsoft.Extensions.Logging;
using eBRestarter.Application.Browsers.ObjectArchetypes.Enums;
using eBRestarter.Application.Browsers.ObjectArchetypes.Models;
using eBRestarter.Application.Browsers.Ports.Inbound;
using eBRestarter.Application.Browsers.UseCases;
using eBRestarter.Application.Common.Attributes;
using eBRestarter.Application.Common.ObjectArchetypes.Constants;
using eBRestarter.Application.Platform.ObjectArchetypes.DTOs;
using eBRestarter.Presentation.BehavioralComponents.Providers.Interfaces;
using eBRestarter.Presentation.BehavioralComponents.Services.Interfaces;
using eBRestarter.Presentation.ObjectArchetypes.Enums;

namespace eBRestarter.Presentation.UIStateComponents.ViewModels.Components;

/// <summary>
/// One supported browser: install state, version, download with progress and whether the restarter uses it.
/// </summary>
public sealed partial class ViewModelBrowserItem : ObservableObject
{
    private const string KeyBrowserNotInstalled = "Browser_NotInstalled";
    private const string KeyBrowserVersionPrefix = "Browser_VersionPrefix";
    private const string KeyInstallDialogQuestion = "Install_DialogQuestion";
    private const string KeyInstallDialogTitle = "Install_DialogTitle";
    private const string KeyInstallFailedMessage = "Install_FailedMessage";
    private const string KeyInstallFailedTitle = "Install_FailedTitle";
    private const string KeyInstallFinishedMessage = "Install_FinishedMessage";
    private const string KeyInstallFinishedTitle = "Install_FinishedTitle";

    private readonly IDialogService _dialogService;
    private readonly ILogger<ViewModelBrowserItem> _logger;
    private readonly DownloadBrowserUseCase _downloadBrowserUseCase;
    private readonly IInboundPortBrowserCatalog _browserCatalog;
    private readonly ILocalizationProvider _localizationService;

    private BrowserInfo _browserInfo;
    private CancellationTokenSource? _downloadCancellationTokenSource;


    public ViewModelBrowserItem(
        BrowserInfo browserInfo,
        DownloadBrowserUseCase downloadBrowserUseCase,
        IInboundPortBrowserCatalog browserCatalog,
        IDialogService dialogService,
        ILocalizationProvider localizationService,
        ILogger<ViewModelBrowserItem> logger)
    {
        _logger = logger;

        _browserInfo = browserInfo;
        _downloadBrowserUseCase = downloadBrowserUseCase;
        _browserCatalog = browserCatalog;
        _dialogService = dialogService;
        _localizationService = localizationService;

        BrowserVersionText = string.Empty;
        DownloadSizeText = string.Empty;
        RefreshBrowserVersionText();
    }


    public BrowserType BrowserType => _browserInfo.Type;

    [ObservableProperty]
    public partial string BrowserVersionText { get; set; }

    [ObservableProperty]
    public partial double DownloadProgressValue { get; set; }

    [ObservableProperty]
    public partial string DownloadSizeText { get; set; }

    public string HeaderImageBrowser => _browserInfo.IconPath;

    public string HeaderTitleBrowser => _browserInfo.Name;

    public bool IsChooseButtonVisible => _browserInfo.IsInstalled && !IsSelected;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsDownloading))]
    [NotifyPropertyChangedFor(nameof(IsDownloadOfferVisible))]
    [NotifyPropertyChangedFor(nameof(IsDownloadProgressVisible))]
    public partial bool IsDownloadActive { get; set; }

    public bool IsDownloadOfferVisible => !_browserInfo.IsInstalled && !IsDownloadActive;

    public bool IsDownloadProgressVisible => !_browserInfo.IsInstalled && IsDownloadActive;

    public bool IsDownloading => IsDownloadActive;

    /// <summary>
    /// The restarter starts this browser: it is installed and chosen in the settings.
    /// </summary>
    public bool IsInUse => _browserInfo.IsInstalled && IsSelected;

    public bool IsNotInstalled => !_browserInfo.IsInstalled;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsChooseButtonVisible))]
    [NotifyPropertyChangedFor(nameof(IsInUse))]
    public partial bool IsSelected { get; set; }


    private async Task AskToInstallAsync(string installerFilePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(installerFilePath);

        bool installNow = await _dialogService.ShowYesNoDialogAsync(
            _localizationService.RetrieveString(KeyInstallDialogTitle),
            _localizationService.RetrieveString(KeyInstallDialogQuestion));

        if (!installNow)
        {
            return;
        }

        if (await TryRunInstallerAsync(installerFilePath))
        {
            await _dialogService.ShowMessageAsync(
                _localizationService.RetrieveString(KeyInstallFinishedTitle),
                _localizationService.RetrieveString(KeyInstallFinishedMessage),
                DialogIcon.Success);
        }
        else
        {
            await _dialogService.ShowMessageAsync(
                _localizationService.RetrieveString(KeyInstallFailedTitle),
                _localizationService.RetrieveString(KeyInstallFailedMessage),
                DialogIcon.Error);
        }
    }

    // A cancelled Windows prompt for administrator rights or an untrusted installer is no reason for silence: the user
    // learns that the browser was not installed.
    private async Task<bool> TryRunInstallerAsync(string installerFilePath)
    {
        try
        {
            return await _downloadBrowserUseCase.StartInstallerAsync(installerFilePath);
        }
        catch (InvalidOperationException exception)
        {
            LogBrowserInstallerActivity(LogLevel.Error, exception, "The installer could not be run", _browserInfo.Name);

            return false;
        }
    }

    private void CancelDownload()
    {
        _downloadCancellationTokenSource?.Cancel();
        ResetDownloadState();
    }

    [RelayCommand]
    private void ChooseBrowser()
    {
        _browserCatalog.SelectBrowser(_browserInfo.Type);
    }

    private static double FormatMegabytesFromBytes(long byteCount)
    {
        return byteCount / (1024d * 1024d);
    }

    private void NotifyBrowserInstallSnapshotChanged()
    {
        RefreshBrowserVersionText();
        OnPropertyChanged(nameof(IsChooseButtonVisible));
        OnPropertyChanged(nameof(IsDownloadOfferVisible));
        OnPropertyChanged(nameof(IsDownloadProgressVisible));
        OnPropertyChanged(nameof(IsInUse));
        OnPropertyChanged(nameof(IsNotInstalled));
    }

    private void RefreshBrowserVersionText()
    {
        if (_browserInfo.IsInstalled && !IsDownloading)
        {
            string versionDisplayPrefix = _localizationService.RetrieveString(KeyBrowserVersionPrefix);
            BrowserVersionText = $"{versionDisplayPrefix} {_browserInfo.Version}";
        }
        else if (IsDownloading)
        {
            BrowserVersionText = string.Empty;
        }
        else
        {
            BrowserVersionText = _localizationService.RetrieveString(KeyBrowserNotInstalled);
        }
    }

    private void ResetDownloadState()
    {
        IsDownloadActive = false;
        DownloadProgressValue = 0;
        DownloadSizeText = string.Empty;
        RefreshBrowserVersionText();
        _downloadCancellationTokenSource = null;
    }

    [ExceptionBoundary(ExceptionBoundaryKind.ThreadRoot, Justification = "UI background download boundary for downloading and installing browser packages.")]
    private async Task StartDownloadAsync()
    {
        if (string.IsNullOrWhiteSpace(_browserInfo.DownloadUrl))
        {
            LogDownloadUrlMissing(_browserInfo.Name);

            return;
        }

        // Each download keeps its own source: a cancel resets the field right away, and a download started
        // afterwards replaces it, so the field cannot tell whether this download was cancelled.
        CancellationTokenSource cancellationSource = new();
        _downloadCancellationTokenSource = cancellationSource;

        IsDownloadActive = true;
        RefreshBrowserVersionText();

        Progress<DownloadProgressStatus> progressHandler = new(downloadProgressStatus =>
        {
            DownloadProgressValue = downloadProgressStatus.Percentage;
            DownloadSizeText = $"{FormatMegabytesFromBytes(downloadProgressStatus.BytesReceived):0.00} MB / {FormatMegabytesFromBytes(downloadProgressStatus.TotalBytes):0.00} MB";
        });

        try
        {
            string downloadPath = await _downloadBrowserUseCase.DownloadInstallerAsync(
                _browserInfo.Name,
                _browserInfo.DownloadUrl,
                progressHandler,
                cancellationSource.Token);

            await AskToInstallAsync(downloadPath);
        }
        catch (OperationCanceledException) when (cancellationSource.IsCancellationRequested)
        {
            if (_logger.IsEnabled(LogLevel.Debug))
            {
                LogBrowserInstallerActivity(LogLevel.Debug, null, "Download was cancelled by the user; cleaning up the partial file", _browserInfo.Name);
            }

            _downloadBrowserUseCase.CleanupPartialDownload(_browserInfo.Name);
        }
        catch (Exception ex)
        {
            LogBrowserInstallerActivity(LogLevel.Error, ex, "Downloading or installing failed", _browserInfo.Name);
            _downloadBrowserUseCase.CleanupPartialDownload(_browserInfo.Name);
        }
        finally
        {
            // After a cancel the entry is already reset, and it may belong to a newer download by now.
            if (ReferenceEquals(_downloadCancellationTokenSource, cancellationSource))
            {
                ResetDownloadState();
            }

            cancellationSource.Dispose();
        }
    }

    [RelayCommand(AllowConcurrentExecutions = true)]
    private async Task ToggleDownloadAsync()
    {
        if (IsDownloadActive)
        {
            CancelDownload();
        }
        else
        {
            await StartDownloadAsync();
        }
    }

    public void Update(BrowserInfo updatedBrowserInfo)
    {
        ArgumentNullException.ThrowIfNull(updatedBrowserInfo);

        if (_browserInfo.IsInstalled == updatedBrowserInfo.IsInstalled && _browserInfo.Version == updatedBrowserInfo.Version)
        {
            return;
        }

        _browserInfo = updatedBrowserInfo;
        NotifyBrowserInstallSnapshotChanged();
    }

    [LoggerMessage(
        EventId = LogEventIds.Update.BrowserInstallerCleanupFailed,
        Message = "{Details} for {BrowserName}.")]
    private partial void LogBrowserInstallerActivity(LogLevel level, Exception? exception, string details, string browserName);

    [LoggerMessage(
        EventId = LogEventIds.Update.UpdateDownloadUrlMissing,
        Level = LogLevel.Warning,
        Message = "No download URL is configured for {BrowserName}; the download was not started.")]
    private partial void LogDownloadUrlMissing(string browserName);
}
