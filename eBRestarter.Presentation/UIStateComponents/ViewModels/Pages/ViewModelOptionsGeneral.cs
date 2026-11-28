using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;
using eBRestarter.Core.Application.AutoLogon.ObjectArchetypes.DTOs;
using eBRestarter.Core.Application.AutoLogon.UseCases;
using eBRestarter.Core.Application.Common.Attributes;
using eBRestarter.Core.Application.Common.ObjectArchetypes.Constants;
using eBRestarter.Core.Application.ComputerRestart.UseCases;
using eBRestarter.Core.Application.Settings.Ports.Inbound;
using eBRestarter.Core.Application.Settings.UseCases;
using eBRestarter.Core.Application.Update.UseCases;
using eBRestarter.Core.Domain.ValueObjects;
using eBRestarter.Presentation.BehavioralComponents.Extensions;
using eBRestarter.Presentation.BehavioralComponents.Handlers.Interfaces;
using eBRestarter.Presentation.BehavioralComponents.Providers.Interfaces;
using eBRestarter.Presentation.BehavioralComponents.Services.Interfaces;
using eBRestarter.Presentation.ObjectArchetypes.DTOs.Options;
using eBRestarter.Presentation.ObjectArchetypes.Enums;

namespace eBRestarter.Presentation.UIStateComponents.ViewModels.Pages;

/// <summary>
/// General options: computer restart schedule, language, theme, autostart, auto-logon and updates.
/// </summary>
public sealed partial class ViewModelOptionsGeneral : ObservableObject, IDisposable
{
    private const string DarkThemeName = "Dark";
    private const string LightThemeName = "Light";
    private const string LanguageCodeEnglish = "en-US";
    private const string LanguageCodeGerman = "de-DE";
    private const int GermanLanguageIndex = 0;
    private const string GeneralErrorKey = "General_Error";
    private const string GeneralInfoKey = "General_Info";
    private const string GeneralSuccessKey = "General_Success";
    private const string KeyAdminRequired = "Options_AdminRequired";
    private const string KeyAutoLogonActivated = "Options_AutoLogon_Success";
    private const string KeyAutoLogonDeactivated = "Options_AutoLogon_Deactivated";
    private const string KeyAutoLogonDomainError = "Options_AutoLogon_DomainError";
    private const string KeyAutoLogonValidationError = "Options_AutoLogon_ValidationError";
    private const string KeyAutoLogonWindowsHelloErrorMessage = "Options_AutoLogon_WindowsHelloErrorMessage";
    private const string KeyAutoLogonWindowsHelloErrorTitle = "Options_AutoLogon_WindowsHelloErrorTitle";
    private const string KeyLanguageChangedRestartMessage = "Options_LanguageChanged_Restart_Message";
    private const string KeyLanguageChangedRestartTitle = "Options_LanguageChanged_Restart_Title";
    private const string KeyRestartStatusNone = "Options_RestartStatus_None";
    private const string KeyRestartStatusScheduled = "Options_RestartStatus_Scheduled";
    private const string KeyUnexpectedErrorSeeLog = "General_UnexpectedErrorSeeLog";
    private const string KeyUpdateAvailable = "Options_UpdateAvailable";
    private const string KeyUpdateAvailablePromptMessage = "Options_UpdatePrompt_Message";
    private const string KeyUpdateAvailableTitle = "Options_UpdateAvailable_Title";
    private const string KeyUpdateCheckErrorMessage = "Options_UpdateCheckError_Message";
    private const string KeyUpdateErrorTitle = "Options_UpdateError_Title";
    private const string KeyUpdateFailedMessage = "Options_UpdateFailed_Message";
    private const string KeyUpdateFailedTitle = "Options_UpdateFailed_Title";
    private const string KeyUpdateNoUpdateMessage = "Options_UpdateNoUpdate_Message";
    private const string KeyUpdateNoUpdateTitle = "Options_UpdateNoUpdate_Title";

    private readonly IAppRestarter _appRestarter;
    private readonly ConfigureAutoLogonUseCase _configureAutoLogonUseCase;
    private readonly IDialogService _dialogService;
    private readonly ILanguageHandler _languageHandler;
    private readonly ILocalizationProvider _localization;
    private readonly ILogger<ViewModelOptionsGeneral> _logger;
    private readonly ManageApplicationUpdatesUseCase _manageApplicationUpdatesUseCase;
    private readonly OpenSettingsFolderUseCase _openSettingsFolderUseCase;
    private readonly ScheduleComputerRestartUseCase _scheduleComputerRestartUseCase;
    private readonly IInboundPortSettingsStore _settingsStore;
    private readonly IThemeHandler _themeHandler;
    private readonly ToggleAppAutoStartUseCase _toggleAppAutoStartUseCase;
    private readonly IUiDispatcher _uiDispatcher;

    private volatile bool _disposed;
    private bool _isInitializing = true;

    public ViewModelOptionsGeneral(
        IAppRestarter appRestarter,
        ConfigureAutoLogonUseCase configureAutoLogonUseCase,
        IDialogService dialogService,
        ILanguageHandler languageHandler,
        ILocalizationProvider localization,
        ILogger<ViewModelOptionsGeneral> logger,
        ManageApplicationUpdatesUseCase manageApplicationUpdatesUseCase,
        OpenSettingsFolderUseCase openSettingsFolderUseCase,
        ScheduleComputerRestartUseCase scheduleComputerRestartUseCase,
        IInboundPortSettingsStore settingsStore,
        IThemeHandler themeHandler,
        ToggleAppAutoStartUseCase toggleAppAutoStartUseCase,
        IUIOptionsProvider uiOptionsProvider,
        IUiDispatcher uiDispatcher)
    {
        _appRestarter = appRestarter;
        _configureAutoLogonUseCase = configureAutoLogonUseCase;
        _dialogService = dialogService;
        _languageHandler = languageHandler;
        _localization = localization;
        _logger = logger;
        _manageApplicationUpdatesUseCase = manageApplicationUpdatesUseCase;
        _openSettingsFolderUseCase = openSettingsFolderUseCase;
        _scheduleComputerRestartUseCase = scheduleComputerRestartUseCase;
        _settingsStore = settingsStore;
        _themeHandler = themeHandler;
        _toggleAppAutoStartUseCase = toggleAppAutoStartUseCase;
        _uiDispatcher = uiDispatcher;

        ComputerRestartList = new ReadOnlyCollection<ComputerRestartOption>([.. uiOptionsProvider.GetComputerRestartOptions()]);
        LanguageList = new ReadOnlyCollection<LanguageOption>([.. uiOptionsProvider.GetAvailableLanguages()]);
        ThemeList = new ReadOnlyCollection<ThemeOption>([.. uiOptionsProvider.GetAvailableThemes()]);

        var config = _settingsStore.Current;
        ComputerRestartClockTime = Math.Clamp(config.Computer.RestartClockTime, ComputerRestartClockTimeMin, ComputerRestartClockTimeMax);
        SelectedComputerRestartOption = ComputerRestartList.FirstOrDefault(option => option.Days == config.Computer.ComputerRestartIntervalDays) ?? ComputerRestartList[0];
        SelectedLanguageOption = LanguageList.FirstOrDefault(option => option.Index == config.Settings.Language) ?? LanguageList[0];
        SelectedThemeOption = ThemeList.FirstOrDefault(option => option.Theme == ToAppTheme(config.Settings.Theme)) ?? ThemeList[0];
        UpdateRestartUiState(config.Computer);

        _isInitializing = false;

        _settingsStore.Changed += OnSettingsChanged;

        InitializeAutoStartAsync().Forget(_logger, nameof(InitializeAutoStartAsync));
    }

    public int ComputerRestartClockTimeMax => ScheduleComputerRestartUseCase.LatestRestartHour;
    public int ComputerRestartClockTimeMin => ScheduleComputerRestartUseCase.EarliestRestartHour;

    public ReadOnlyCollection<ComputerRestartOption> ComputerRestartList { get; }
    public ReadOnlyCollection<LanguageOption> LanguageList { get; }
    public ReadOnlyCollection<ThemeOption> ThemeList { get; }

    [ObservableProperty] public partial int ComputerRestartClockTime { get; set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(CheckForUpdatesCommand))]
    public partial bool IsCheckingForUpdates { get; set; }

    [ObservableProperty] public partial bool IsRestartSliderVisible { get; set; }
    [ObservableProperty] public partial bool IsUpdateAvailable { get; set; }
    [ObservableProperty] public partial string RestartStatusText { get; set; } = string.Empty;
    [ObservableProperty] public partial ComputerRestartOption SelectedComputerRestartOption { get; set; }
    [ObservableProperty] public partial LanguageOption SelectedLanguageOption { get; set; }
    [ObservableProperty] public partial ThemeOption SelectedThemeOption { get; set; }
    [ObservableProperty] public partial bool StartWithWindows { get; set; }
    [ObservableProperty] public partial string UpdateMessage { get; set; } = string.Empty;

    partial void OnComputerRestartClockTimeChanged(int value)
    {
        int clamped = Math.Clamp(value, ComputerRestartClockTimeMin, ComputerRestartClockTimeMax);
        if (value != clamped)
        {
            ComputerRestartClockTime = clamped;
            return;
        }

        UpdateRestartSchedule();
    }

    partial void OnSelectedComputerRestartOptionChanged(ComputerRestartOption value) => UpdateRestartSchedule();

    partial void OnStartWithWindowsChanged(bool value)
    {
        if (!_isInitializing)
        {
            _toggleAppAutoStartUseCase.ToggleAsync(value).Forget(_logger, nameof(ToggleAppAutoStartUseCase.ToggleAsync));
        }
    }

    partial void OnSelectedLanguageOptionChanged(LanguageOption value)
    {
        if (value is null || _isInitializing)
        {
            return;
        }

        ChangeLanguageAsync(value).Forget(_logger, nameof(ChangeLanguageAsync));
    }

    partial void OnSelectedThemeOptionChanged(ThemeOption value)
    {
        if (value is null || _isInitializing)
        {
            return;
        }

        ApplyTheme(value.Theme);
    }

    [RelayCommand(CanExecute = nameof(CanCheckForUpdates))]
    [ExceptionBoundary(ExceptionBoundaryKind.ThreadRoot, Justification = "UI command boundary for manual application update check.")]
    private async Task CheckForUpdatesAsync()
    {
        IsCheckingForUpdates = true;

        try
        {
            var response = await _manageApplicationUpdatesUseCase.CheckForUpdatesAsync();

            if (response.IsUpdateAvailable)
            {
                IsUpdateAvailable = true;
                UpdateMessage = string.Format(CultureInfo.CurrentCulture, _localization.RetrieveString(KeyUpdateAvailable), response.LatestVersion);

                string dialogMessage = string.Format(CultureInfo.CurrentCulture, _localization.RetrieveString(KeyUpdateAvailablePromptMessage), UpdateMessage);
                bool userWantsUpdate = await _dialogService.ShowConfirmationAsync(_localization.RetrieveString(KeyUpdateAvailableTitle), dialogMessage);

                if (userWantsUpdate)
                {
                    await PerformUpdateCoreAsync();
                }
            }
            else
            {
                IsUpdateAvailable = false;
                UpdateMessage = string.Empty;

                await _dialogService.ShowMessageAsync(
                    _localization.RetrieveString(KeyUpdateNoUpdateTitle),
                    _localization.RetrieveString(KeyUpdateNoUpdateMessage),
                    DialogIcon.Information);
            }
        }
        catch (Exception exception)
        {
            _logger.LogError(LogEventIds.Update.UpdateCheckFailed, exception, "Checking for application updates failed.");

            await _dialogService.ShowMessageAsync(
                _localization.RetrieveString(KeyUpdateErrorTitle),
                _localization.RetrieveString(KeyUpdateCheckErrorMessage),
                DialogIcon.Error);
        }
        finally
        {
            IsCheckingForUpdates = false;
        }
    }

    [RelayCommand]
    private async Task ConfigureAutoLogonAsync()
    {
        var preconditions = _configureAutoLogonUseCase.RetrievePreconditions();

        var dialogResult = await _dialogService.ShowAutoLogonDialogAsync(
            preconditions.CurrentUser,
            preconditions.CurrentDomain,
            preconditions.IsPasswordlessAuthEnabled,
            preconditions.IsAdministrator);

        if (dialogResult is null)
        {
            return;
        }

        var result = _configureAutoLogonUseCase.Execute(new ConfigureAutoLogonRequest(
            IsDeactivateAction: dialogResult.IsDeactivateAction,
            DisablePasswordlessMode: dialogResult.DisablePasswordlessMode,
            RestorePasswordlessMode: dialogResult.RestorePasswordlessMode,
            Username: dialogResult.Credentials?.Username,
            Domain: dialogResult.Credentials?.Domain,
            Password: dialogResult.Credentials?.Password));

        var (titleKey, messageKey, icon) = result switch
        {
            AutoLogonDeactivated => (GeneralInfoKey, KeyAutoLogonDeactivated, DialogIcon.None),
            AutoLogonActivated => (GeneralSuccessKey, KeyAutoLogonActivated, DialogIcon.None),
            AutoLogonWindowsHelloBlockActive => (KeyAutoLogonWindowsHelloErrorTitle, KeyAutoLogonWindowsHelloErrorMessage, DialogIcon.Error),
            AutoLogonAdminRequired => (GeneralErrorKey, KeyAdminRequired, DialogIcon.Error),
            AutoLogonValidationError => (GeneralErrorKey, KeyAutoLogonValidationError, DialogIcon.None),
            AutoLogonDomainError => (GeneralErrorKey, KeyAutoLogonDomainError, DialogIcon.None),
            _ => (GeneralErrorKey, KeyUnexpectedErrorSeeLog, DialogIcon.Error),
        };

        await _dialogService.ShowMessageAsync(_localization.RetrieveString(titleKey), _localization.RetrieveString(messageKey), icon);
    }

    [RelayCommand]
    private void OpenSettingsDataFolder() => _openSettingsFolderUseCase.Execute();

    [RelayCommand]
    private Task PerformUpdateAsync() => PerformUpdateCoreAsync();

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _settingsStore.Changed -= OnSettingsChanged;
    }

    private bool CanCheckForUpdates() => !IsCheckingForUpdates;

    private static AppTheme ToAppTheme(string? themeName) =>
        string.Equals(themeName, DarkThemeName, StringComparison.OrdinalIgnoreCase) ? AppTheme.Dark : AppTheme.Light;

    private void ApplyTheme(AppTheme theme)
    {
        string themeName = theme == AppTheme.Dark ? DarkThemeName : LightThemeName;

        _themeHandler.SetTheme(theme);
        _settingsStore.Update(config => config with { Settings = config.Settings with { Theme = themeName } });
    }

    private async Task ChangeLanguageAsync(LanguageOption option)
    {
        _settingsStore.Update(config => config with { Settings = config.Settings with { Language = option.Index } });

        string newLanguageCode = option.Index == GermanLanguageIndex ? LanguageCodeGerman : LanguageCodeEnglish;

        if (_languageHandler.CurrentLanguageCode == newLanguageCode)
        {
            return;
        }

        _languageHandler.SetLanguageOption(newLanguageCode);

        bool restartNow = await _dialogService.ShowConfirmationAsync(
            _localization.RetrieveString(KeyLanguageChangedRestartTitle),
            _localization.RetrieveString(KeyLanguageChangedRestartMessage));

        if (restartNow)
        {
            _appRestarter.Restart();
        }
    }

    private async Task InitializeAutoStartAsync()
    {
        bool isEnabled = await _toggleAppAutoStartUseCase.InitializeAndGetStateAsync();

        _uiDispatcher.TryEnqueue(() =>
        {
            _isInitializing = true;
            StartWithWindows = isEnabled;
            _isInitializing = false;
        });
    }

    private void OnSettingsChanged(object? sender, AppConfig config)
    {
        if (!_disposed)
        {
            _uiDispatcher.TryEnqueue(() => UpdateRestartUiState(config.Computer));
        }
    }

    [ExceptionBoundary(ExceptionBoundaryKind.ThreadRoot, Justification = "UI execution boundary for application update installation.")]
    private async Task PerformUpdateCoreAsync()
    {
        IsCheckingForUpdates = true;

        try
        {
            await _manageApplicationUpdatesUseCase.PerformUpdateAsync();
        }
        catch (Exception exception)
        {
            _logger.LogError(LogEventIds.Update.UpdateDownloaded, exception, "Performing the application update failed.");

            await _dialogService.ShowMessageAsync(
                _localization.RetrieveString(KeyUpdateFailedTitle),
                _localization.RetrieveString(KeyUpdateFailedMessage),
                DialogIcon.Error);
        }
        finally
        {
            IsCheckingForUpdates = false;
        }
    }

    private void UpdateRestartSchedule()
    {
        if (_isInitializing || SelectedComputerRestartOption is null)
        {
            return;
        }

        var schedule = _scheduleComputerRestartUseCase.UpdateSchedule(SelectedComputerRestartOption.Days, ComputerRestartClockTime);
        UpdateRestartUiState(schedule);
    }

    private void UpdateRestartUiState(ComputerRestartSettings schedule)
    {
        IsRestartSliderVisible = schedule.IsEnabled;

        if (!schedule.IsEnabled || schedule.NextRestartDate is not { } nextRestart)
        {
            RestartStatusText = _localization.RetrieveString(KeyRestartStatusNone);
            return;
        }

        RestartStatusText = string.Format(
            CultureInfo.CurrentCulture,
            _localization.RetrieveString(KeyRestartStatusScheduled),
            nextRestart.ToString("dd.MM.yyyy", CultureInfo.CurrentCulture),
            nextRestart.ToString("HH", CultureInfo.InvariantCulture));
    }
}
