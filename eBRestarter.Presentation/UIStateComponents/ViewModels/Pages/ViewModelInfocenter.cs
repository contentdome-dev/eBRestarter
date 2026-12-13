using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System;
using System.Threading.Tasks;

using Microsoft.Extensions.Logging;
using eBRestarter.Application.Common.Attributes;
using eBRestarter.Application.Common.ObjectArchetypes.Constants;
using eBRestarter.Application.SystemInfo.Ports.Inbound;
using eBRestarter.Presentation.BehavioralComponents.Providers.Interfaces;
using eBRestarter.Presentation.BehavioralComponents.Services.Interfaces;
using eBRestarter.Presentation.ObjectArchetypes.Enums;
using eBRestarter.Application.SystemInfo.ObjectArchetypes.DTOs;

namespace eBRestarter.Presentation.UIStateComponents.ViewModels.Pages;

/// <summary>
/// Info center: hardware and Windows details of this PC, copyable for support requests, plus download pages and credits.
/// </summary>
public sealed partial class ViewModelInfocenter : ObservableObject
{
    private const string CopyFailedResourceKey = "General_CopyFailed";
    private const string ErrorTitleResourceKey = "General_Error";
    private const string InfocenterBrowserPrefixResourceKey = "Infocenter_BrowserPrefix";
    private const string InfocenterBuildPrefixResourceKey = "Infocenter_BuildPrefix";
    private const string InfocenterEditionPrefixResourceKey = "Infocenter_EditionPrefix";
    private const string InfocenterGraphicsPrefixResourceKey = "Infocenter_GraphicsPrefix";
    private const string InfocenterLoadFailedResourceKey = "Infocenter_LoadFailed";
    private const string InfocenterLoadingResourceKey = "Infocenter_Loading";
    private const string InfocenterProcessorPrefixResourceKey = "Infocenter_ProcessorPrefix";
    private const string InfocenterRamPrefixResourceKey = "Infocenter_RamPrefix";
    private const string InfocenterVersionPrefixResourceKey = "Infocenter_VersionPrefix";

    private readonly IClipboardService _clipboardService;
    private readonly IDialogService _dialogService;
    private readonly ILogger<ViewModelInfocenter> _logger;
    private readonly ILocalizationProvider _localizationService;
    private readonly IInboundPortSystemInformationProvider _systemInformationProvider;
    private readonly IUrlLauncher _urlLauncher;

    [ObservableProperty] public partial string BrowserText { get; set; } = string.Empty;
    [ObservableProperty] public partial string GraphicsText { get; set; } = string.Empty;
    [ObservableProperty] public partial string OsBuildText { get; set; } = string.Empty;
    [ObservableProperty] public partial string OsEditionText { get; set; } = string.Empty;
    [ObservableProperty] public partial string OsVersionText { get; set; } = string.Empty;
    [ObservableProperty] public partial string ProcessorText { get; set; } = string.Empty;
    [ObservableProperty] public partial string RamText { get; set; } = string.Empty;

    public ViewModelInfocenter(
        IClipboardService clipboardService,
        IDialogService dialogService,
        ILocalizationProvider localizationService,
        ILogger<ViewModelInfocenter> logger,
        IInboundPortSystemInformationProvider systemInformationProvider,
        IUrlLauncher urlLauncher)
    {
        _clipboardService = clipboardService;
        _urlLauncher = urlLauncher;
        _logger = logger;
        _dialogService = dialogService;
        _localizationService = localizationService;
        _systemInformationProvider = systemInformationProvider;

        string loadingPlaceholder = _localizationService.RetrieveString(InfocenterLoadingResourceKey);
        BrowserText = loadingPlaceholder;
        GraphicsText = loadingPlaceholder;
        OsBuildText = loadingPlaceholder;
        OsEditionText = loadingPlaceholder;
        OsVersionText = loadingPlaceholder;
        ProcessorText = loadingPlaceholder;
        RamText = loadingPlaceholder;

        _ = LoadDataAsync();
    }

    [RelayCommand]
    private Task CopyHardwareAsync()
    {
        string text = FormatLines(
            (InfocenterProcessorPrefixResourceKey, ProcessorText),
            (InfocenterGraphicsPrefixResourceKey, GraphicsText),
            (InfocenterRamPrefixResourceKey, RamText));
        return CopyAsync(text);
    }

    [RelayCommand]
    private Task CopyWindowsAsync()
    {
        string text = FormatLines(
            (InfocenterEditionPrefixResourceKey, OsEditionText),
            (InfocenterVersionPrefixResourceKey, OsVersionText),
            (InfocenterBuildPrefixResourceKey, OsBuildText),
            (InfocenterBrowserPrefixResourceKey, BrowserText));
        return CopyAsync(text);
    }

    private Task CopyAsync(string text)
    {
        if (_clipboardService.TrySetText(text))
        {
            return Task.CompletedTask;
        }

        return _dialogService.ShowMessageAsync(
            _localizationService.RetrieveString(ErrorTitleResourceKey),
            _localizationService.RetrieveString(CopyFailedResourceKey),
            DialogIcon.Error);
    }

    [RelayCommand]
    public void OpenSupportWebsite(string? url)
    {
        if (!string.IsNullOrWhiteSpace(url))
        {
            _urlLauncher.OpenUrl(url);
        }
    }

    [RelayCommand]
    private Task ShowAboutInfoAsync() => _dialogService.ShowAboutDialogAsync();

    /// <summary>
    /// One "Label: value" line per row, as pasted into a support request.
    /// </summary>
    private string FormatLines(params (string LabelKey, string Value)[] rows)
    {
        string[] lines = new string[rows.Length];
        for (int index = 0; index < rows.Length; index++)
        {
            string label = _localizationService.RetrieveString(rows[index].LabelKey);
            lines[index] = $"{label} {rows[index].Value}";
        }

        return string.Join(Environment.NewLine, lines);
    }

    [ExceptionBoundary(ExceptionBoundaryKind.DegradationBoundary, Justification = "Degradation boundary for hardware and OS info loading with localized error message fallbacks.")]
    private async Task LoadDataAsync()
    {
        try
        {
            SystemInformationResponse systemInformation = await _systemInformationProvider.RetrieveAsync();

            ProcessorText = systemInformation.ProcessorName;
            GraphicsText = systemInformation.GraphicsCardName;
            RamText = systemInformation.InstalledRam;
            OsEditionText = systemInformation.OsEdition;
            OsVersionText = systemInformation.OsDisplayVersion;
            OsBuildText = systemInformation.OsBuildVersion;
            BrowserText = systemInformation.StandardBrowserName;
        }
        catch (Exception exception)
        {
            LogSystemInfoLoadFailed(exception);

            string failureMessage = _localizationService.RetrieveString(InfocenterLoadFailedResourceKey);
            BrowserText = failureMessage;
            GraphicsText = failureMessage;
            OsBuildText = failureMessage;
            OsEditionText = failureMessage;
            OsVersionText = failureMessage;
            ProcessorText = failureMessage;
            RamText = failureMessage;
        }
    }

    [LoggerMessage(
        EventId = LogEventIds.OperatingSystem.WmiQueryFailed,
        Level = LogLevel.Error,
        Message = "Loading hardware and operating system information failed.")]
    private partial void LogSystemInfoLoadFailed(Exception exception);
}
