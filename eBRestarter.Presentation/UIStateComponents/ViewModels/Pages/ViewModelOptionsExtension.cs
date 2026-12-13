using System.Collections.ObjectModel;
using System.Diagnostics.CodeAnalysis;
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
using eBRestarter.Presentation.ObjectArchetypes.DTOs.Options;
using eBRestarter.Presentation.ObjectArchetypes.Enums;

namespace eBRestarter.Presentation.UIStateComponents.ViewModels.Pages;

/// <summary>
/// Settings of the TabRestarter browser extension.
/// </summary>
public sealed partial class ViewModelOptionsExtension : ObservableObject
{
    private const string ExtensionConfigErrorMessageKey = "BrowserExtension_Config_Error_Message";
    private const string ExtensionFolderOpenErrorMessageKey = "Options_ExtensionFolderOpenError_Message";
    private const string ExtensionFolderOpenErrorTitleKey = "Options_ExtensionFolderOpenError_Title";
    private const string GeneralErrorKey = "General_Error";
    private const int GermanLanguageIndex = 0;
    private const int EnglishLanguageIndex = 1;
    private const string SavedSuccessfullyKey = "Options_SavedSuccessfully";

    private static readonly TimeSpan SaveStatusDisplayDuration = TimeSpan.FromSeconds(3);

    private readonly IDialogService _dialogService;
    private readonly IInboundPortTabRestarterExtensionService _extensionService;
    private readonly ILocalizationProvider _localization;
    private readonly ILogger<ViewModelOptionsExtension> _logger;
    private readonly TimeProvider _timeProvider;

    private int _saveCount;

    public ViewModelOptionsExtension(
        IDialogService dialogService,
        IInboundPortTabRestarterExtensionService extensionService,
        ILocalizationProvider localization,
        ILogger<ViewModelOptionsExtension> logger,
        IUIOptionsProvider uiOptionsProvider,
        TimeProvider timeProvider)
    {
        _dialogService = dialogService;
        _extensionService = extensionService;
        _localization = localization;
        _logger = logger;
        _timeProvider = timeProvider;

        ExtensionLanguages = new ReadOnlyCollection<LanguageOption>([.. uiOptionsProvider.GetAvailableLanguages()]);
        if (ExtensionLanguages.Count == 0)
        {
            throw new InvalidOperationException("Requires at least one language entry.");
        }

        SelectedExtensionLanguage = ExtensionLanguages[0];

        _extensionService.EnsureDeployed();
        ApplySettings(_extensionService.LoadSettings());
    }

    public ReadOnlyCollection<LanguageOption> ExtensionLanguages { get; }
    public int ExtensionWaitTimeMinutesMax => TabRestarterSettings.MaximumWaitMinutes;

    public int ExtensionWaitTimeMinutesMin => TabRestarterSettings.MinimumWaitMinutes;

    [ObservableProperty] public partial string ExtensionSaveStatus { get; set; } = string.Empty;
    [ObservableProperty] public partial string ExtensionUrl { get; set; } = string.Empty;
    [ObservableProperty] public partial double ExtensionWaitTimeMinutes { get; set; } = 3;
    [ObservableProperty] public partial LanguageOption SelectedExtensionLanguage { get; set; }

    /// <summary>
    /// Keeps the wait time within the limits, also for a value from an older config file. An empty number box
    /// reports <see cref="double.NaN"/>; the field then shows the previous value again.
    /// </summary>
    partial void OnExtensionWaitTimeMinutesChanged(double oldValue, double newValue)
    {
        double validValue;
        if (double.IsNaN(newValue))
        {
            validValue = oldValue;
        }
        else
        {
            validValue = Math.Clamp(newValue, ExtensionWaitTimeMinutesMin, ExtensionWaitTimeMinutesMax);
        }

        if (!validValue.Equals(newValue))
        {
            ExtensionWaitTimeMinutes = validValue;
        }
    }

    [RelayCommand]
    [ExceptionBoundary(ExceptionBoundaryKind.ThreadRoot, Justification = "UI command boundary for opening extension folder in file browser.")]
    private async Task OpenExtensionFolderAsync()
    {
        try
        {
            _extensionService.OpenExtensionFolder();
        }
        catch (Exception exception)
        {
            LogOpenExtensionFolderFailed(exception);

            await _dialogService.ShowMessageAsync(
                _localization.RetrieveString(ExtensionFolderOpenErrorTitleKey),
                _localization.RetrieveString(ExtensionFolderOpenErrorMessageKey),
                DialogIcon.Error);
        }
    }

    [RelayCommand]
    [ExceptionBoundary(ExceptionBoundaryKind.ThreadRoot, Justification = "UI command boundary for saving browser extension configuration.")]
    private async Task SaveExtensionConfigAsync()
    {
        try
        {
            TabRestarterLanguage language = SelectedExtensionLanguage?.Index == EnglishLanguageIndex ? TabRestarterLanguage.English : TabRestarterLanguage.German;
            TabRestarterSettings settings = _extensionService.SaveSettings(language, TimeSpan.FromMinutes(ExtensionWaitTimeMinutes));

            ExtensionUrl = settings.TargetUrl;
            ExtensionSaveStatus = _localization.RetrieveString(SavedSuccessfullyKey);

            // Not awaited, so the save button is available again right away.
            HideSaveStatusLaterAsync(++_saveCount).Forget(_logger, nameof(HideSaveStatusLaterAsync));
        }
        catch (Exception exception)
        {
            LogExtensionConfigWriteFailed(exception);

            await _dialogService.ShowMessageAsync(
                _localization.RetrieveString(GeneralErrorKey),
                _localization.RetrieveString(ExtensionConfigErrorMessageKey),
                DialogIcon.Error);
        }
    }

    private async Task HideSaveStatusLaterAsync(int save)
    {
        await Task.Delay(SaveStatusDisplayDuration, _timeProvider);

        // A later save shows its own confirmation, which must stay for its full duration.
        if (save == _saveCount)
        {
            ExtensionSaveStatus = string.Empty;
        }
    }

    private void ApplySettings(TabRestarterSettings? settings)
    {
        if (settings is null)
        {
            return;
        }

        ExtensionUrl = settings.TargetUrl;
        ExtensionWaitTimeMinutes = settings.WaitTime.TotalMinutes;

        int languageIndex = settings.Language == TabRestarterLanguage.English ? EnglishLanguageIndex : GermanLanguageIndex;
        LanguageOption? matchingLanguage = ExtensionLanguages.FirstOrDefault(option => option.Index == languageIndex);
        if (matchingLanguage is not null)
        {
            SelectedExtensionLanguage = matchingLanguage;
        }
    }

    [LoggerMessage(
        EventId = LogEventIds.UserInterface.ViewModelOperationFailed,
        Level = LogLevel.Error,
        Message = "Opening the browser extension folder failed.")]
    private partial void LogOpenExtensionFolderFailed(Exception exception);

    [LoggerMessage(
        EventId = LogEventIds.UserInterface.ExtensionConfigWriteFailed,
        Level = LogLevel.Error,
        Message = "Writing the browser extension configuration failed.")]
    private partial void LogExtensionConfigWriteFailed(Exception exception);
}
