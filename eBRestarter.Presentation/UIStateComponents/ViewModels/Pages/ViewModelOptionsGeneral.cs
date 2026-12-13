using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using eBRestarter.Application.AutoLogon.ObjectArchetypes.DTOs;
using eBRestarter.Application.AutoLogon.UseCases;
using eBRestarter.Application.ComputerRestart.UseCases;
using eBRestarter.Application.Settings.ObjectArchetypes.Exceptions;
using eBRestarter.Application.Settings.Ports.Inbound;
using eBRestarter.Application.Settings.UseCases;
using eBRestarter.Domain.ValueObjects;
using eBRestarter.Presentation.BehavioralComponents.Extensions;
using eBRestarter.Presentation.BehavioralComponents.Handlers.Interfaces;
using eBRestarter.Presentation.BehavioralComponents.Providers.Interfaces;
using eBRestarter.Presentation.BehavioralComponents.Services.Interfaces;
using eBRestarter.Presentation.ObjectArchetypes.DTOs.Options;
using eBRestarter.Presentation.ObjectArchetypes.Enums;
using eBRestarter.Presentation.ObjectArchetypes.Models.DialogResults;
using Microsoft.Extensions.Logging;
using System.Collections.ObjectModel;
using System.Globalization;

namespace eBRestarter.Presentation.UIStateComponents.ViewModels.Pages;

/// <summary>
/// General options: computer restart schedule, language, theme, autostart and auto-logon.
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
    private const string KeyAutoStartDisabledInTaskManager = "Options_AutoStartDisabledInTaskManager";
    private const string KeyAutoStartFailed = "Options_AutoStartFailed";
    private const string KeyAutoLogonActivated = "Options_AutoLogon_Success";
    private const string KeyAutoLogonDeactivated = "Options_AutoLogon_Deactivated";
    private const string KeyAutoLogonDomainError = "Options_AutoLogon_DomainError";
    private const string KeyAutoLogonValidationError = "Options_AutoLogon_ValidationError";
    private const string KeyAutoLogonWindowsHelloErrorMessage = "Options_AutoLogon_WindowsHelloErrorMessage";
    private const string KeyAutoLogonWindowsHelloErrorTitle = "Options_AutoLogon_WindowsHelloErrorTitle";
    private const string KeyLanguageChangedRestartMessage = "Options_LanguageChanged_Restart_Message";
    private const string KeyLanguageChangedRestartTitle = "Options_LanguageChanged_Restart_Title";
    private const string KeyRestartFailedMessage = "Options_RestartFailed_Message";
    private const string KeyRestartStatusNone = "Options_RestartStatus_None";
    private const string KeyRestartStatusScheduled = "Options_RestartStatus_Scheduled";
    private const string KeyUnexpectedErrorSeeLog = "General_UnexpectedErrorSeeLog";

    private readonly IAppRestarter _appRestarter;
    private readonly ConfigureAutoLogonUseCase _configureAutoLogonUseCase;
    private readonly IDialogService _dialogService;
    private readonly ILanguageHandler _languageHandler;
    private readonly ILocalizationProvider _localization;
    private readonly ILogger<ViewModelOptionsGeneral> _logger;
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
        _openSettingsFolderUseCase = openSettingsFolderUseCase;
        _scheduleComputerRestartUseCase = scheduleComputerRestartUseCase;
        _settingsStore = settingsStore;
        _themeHandler = themeHandler;
        _toggleAppAutoStartUseCase = toggleAppAutoStartUseCase;
        _uiDispatcher = uiDispatcher;

        ComputerRestartList = uiOptionsProvider.GetComputerRestartOptions().ToList().AsReadOnly();
        LanguageList = uiOptionsProvider.GetAvailableLanguages().ToList().AsReadOnly();
        ThemeList = uiOptionsProvider.GetAvailableThemes().ToList().AsReadOnly();

        AppConfig config = _settingsStore.Current;

        ComputerRestartClockTime = Math.Clamp(config.Computer.RestartClockTime, ComputerRestartClockTimeMin, ComputerRestartClockTimeMax);

        SelectedComputerRestartOption = FindRestartOption(config.Computer.ComputerRestartIntervalDays);

        SelectedLanguageOption = FindLanguageOption(config.Settings.Language);

        SelectedThemeOption = FindThemeOption(config.Settings.Theme);

        UpdateRestartUiState(config.Computer);

        _isInitializing = false;
        _settingsStore.Changed += OnSettingsChanged;

        InitializeAutoStartAsync().Forget(_logger, nameof(InitializeAutoStartAsync));
    }

    public static int ComputerRestartClockTimeMax
    {
        get { return ScheduleComputerRestartUseCase.LatestRestartHour; }
    }

    public static int ComputerRestartClockTimeMin
    {
        get { return ScheduleComputerRestartUseCase.EarliestRestartHour; }
    }

    public ReadOnlyCollection<ComputerRestartOption> ComputerRestartList { get; }
    public ReadOnlyCollection<LanguageOption> LanguageList { get; }
    public ReadOnlyCollection<ThemeOption> ThemeList { get; }

    [ObservableProperty] public partial int ComputerRestartClockTime { get; set; }

    [ObservableProperty] public partial bool IsRestartSliderVisible { get; set; }
    [ObservableProperty] public partial string RestartStatusText { get; set; } = string.Empty;
    [ObservableProperty] public partial ComputerRestartOption SelectedComputerRestartOption { get; set; }
    [ObservableProperty] public partial LanguageOption SelectedLanguageOption { get; set; }
    [ObservableProperty] public partial ThemeOption SelectedThemeOption { get; set; }
    [ObservableProperty] public partial bool StartWithWindows { get; set; }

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

    partial void OnSelectedComputerRestartOptionChanged(ComputerRestartOption value)
    {
        UpdateRestartSchedule();
    }

    partial void OnStartWithWindowsChanged(bool value)
    {
        if (_isInitializing is false)
        {
            ToggleAutoStartAsync(value).Forget(_logger, nameof(ToggleAutoStartAsync));
        }
    }

    // The switch shows what Windows will do: after a failed change, or while the Task Manager keeps the autostart of
    // eBRestarter switched off, it would otherwise stay on without any effect.
    private async Task ToggleAutoStartAsync(bool shouldEnable)
    {
        bool isEnabled;

        string? noticeTitleKey = null;
        string? noticeMessageKey = null;
        DialogIcon noticeIcon = DialogIcon.Information;

        try
        {
            isEnabled = await _toggleAppAutoStartUseCase.ToggleAsync(shouldEnable);

            if (shouldEnable && isEnabled is false)
            {
                noticeTitleKey = GeneralInfoKey;
                noticeMessageKey = KeyAutoStartDisabledInTaskManager;
                noticeIcon = DialogIcon.Information;
            }
        }
        catch (InvalidOperationException exception)
        {
            _logger.LogAutoStartChangeFailed(exception);

            isEnabled = !shouldEnable;

            noticeTitleKey = GeneralErrorKey;
            noticeMessageKey = KeyAutoStartFailed;
            noticeIcon = DialogIcon.Error;
        }
        catch (SettingsNotSavedException)
        {
            // Windows starts eBRestarter as chosen; only the setting is not written yet, which the settings store
            // already reported to the user.
            isEnabled = shouldEnable;
        }

        if (isEnabled != shouldEnable)
        {
            _uiDispatcher.TryEnqueue(() =>
            {
                _isInitializing = true;
                StartWithWindows = isEnabled;
                _isInitializing = false;
            });
        }

        if (noticeTitleKey is not null && noticeMessageKey is not null)
        {
            await _dialogService.ShowMessageAsync(
                _localization.RetrieveString(noticeTitleKey),
                _localization.RetrieveString(noticeMessageKey),
                noticeIcon);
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

    [RelayCommand]
    private async Task ConfigureAutoLogonAsync()
    {
        AutoLogonPreconditions preconditions = _configureAutoLogonUseCase.RetrievePreconditions();

        AutoLogonDialogResult? dialogResult = await _dialogService.ShowAutoLogonDialogAsync(
            preconditions.CurrentUser,
            preconditions.CurrentDomain,
            preconditions.IsPasswordlessAuthEnabled,
            preconditions.IsAdministrator);

        if (dialogResult is null)
        {
            return;
        }

        ConfigureAutoLogonResult result = _configureAutoLogonUseCase.Execute(new ConfigureAutoLogonRequest(
            IsDeactivateAction: dialogResult.IsDeactivateAction,
            DisablePasswordlessMode: dialogResult.DisablePasswordlessMode,
            RestorePasswordlessMode: dialogResult.RestorePasswordlessMode,
            Username: dialogResult.Credentials?.Username,
            Domain: dialogResult.Credentials?.Domain,
            Password: dialogResult.Credentials?.Password));

        string titleKey = GeneralErrorKey;
        string messageKey = KeyUnexpectedErrorSeeLog;
        DialogIcon icon = DialogIcon.Error;

        switch (result)
        {
            case AutoLogonDeactivated:
                titleKey = GeneralInfoKey;
                messageKey = KeyAutoLogonDeactivated;
                icon = DialogIcon.Information;

                break;

            case AutoLogonActivated:
                titleKey = GeneralSuccessKey;
                messageKey = KeyAutoLogonActivated;
                icon = DialogIcon.Success;

                break;

            case AutoLogonWindowsHelloBlockActive:
                titleKey = KeyAutoLogonWindowsHelloErrorTitle;
                messageKey = KeyAutoLogonWindowsHelloErrorMessage;

                break;

            case AutoLogonAdminRequired:
                messageKey = KeyAdminRequired;

                break;

            case AutoLogonValidationError:
                messageKey = KeyAutoLogonValidationError;
                break;

            case AutoLogonDomainError:
                messageKey = KeyAutoLogonDomainError;
                break;
        }

        await _dialogService.ShowMessageAsync(
            _localization.RetrieveString(titleKey),
            _localization.RetrieveString(messageKey),
            icon);
    }

    [RelayCommand]
    private void OpenSettingsDataFolder()
    {
        _openSettingsFolderUseCase.Execute();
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

    private static AppTheme ToAppTheme(string? themeName)
    {
        return string.Equals(themeName, DarkThemeName, StringComparison.OrdinalIgnoreCase) ? AppTheme.Dark : AppTheme.Light;
    }

    private void ApplyTheme(AppTheme theme)
    {
        string themeName = theme == AppTheme.Dark ? DarkThemeName : LightThemeName;

        _themeHandler.SetTheme(theme);

        _settingsStore.Update(config =>
        {
            GeneralSettings updatedSettings = config.Settings with
            {
                Theme = themeName
            };

            return config with
            {
                Settings = updatedSettings
            };
        });
    }

    private async Task ChangeLanguageAsync(LanguageOption option)
    {
        try
        {
            _settingsStore.Update(config =>
            {
                GeneralSettings updatedSettings = config.Settings with
                {
                    Language = option.Index
                };

                return config with
                {
                    Settings = updatedSettings
                };
            });
        }
        catch (SettingsNotSavedException)
        {
            // A restart would read the old language from the file; the settings store already reported the failure.
            return;
        }

        string newLanguageCode = option.Index == GermanLanguageIndex ? LanguageCodeGerman : LanguageCodeEnglish;

        if (_languageHandler.CurrentLanguageCode == newLanguageCode)
        {
            return;
        }

        // The new language applies at the next start. Switching it now would change only the texts built in code,
        // while the pages already shown and the date and number formats would keep the old language.
        bool restartNow = await _dialogService.ShowConfirmationAsync(
            _localization.RetrieveString(KeyLanguageChangedRestartTitle),
            _localization.RetrieveString(KeyLanguageChangedRestartMessage));

        if (restartNow && _appRestarter.TryRestart() is false)
        {
            await _dialogService.ShowMessageAsync(
                _localization.RetrieveString(KeyLanguageChangedRestartTitle),
                _localization.RetrieveString(KeyRestartFailedMessage),
                DialogIcon.Warning);
        }
    }

    private LanguageOption FindLanguageOption(int languageIndex)
    {
        foreach (LanguageOption option in LanguageList)
        {
            if (option.Index == languageIndex)
            {
                return option;
            }
        }

        return LanguageList[0];
    }

    private ComputerRestartOption FindRestartOption(int intervalDays)
    {
        foreach (ComputerRestartOption option in ComputerRestartList)
        {
            if (option.Days == intervalDays)
            {
                return option;
            }
        }

        return ComputerRestartList[0];
    }

    private ThemeOption FindThemeOption(string? themeName)
    {
        AppTheme savedTheme = ToAppTheme(themeName);

        foreach (ThemeOption option in ThemeList)
        {
            if (option.Theme == savedTheme)
            {
                return option;
            }
        }

        return ThemeList[0];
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
        if (_disposed is false)
        {
            // Read the latest settings on the UI thread: two changes on different threads can raise their events in the
            // opposite order, so the snapshot of this event may already be outdated.
            _uiDispatcher.TryEnqueue(() => UpdateRestartUiState(_settingsStore.Current.Computer));
        }
    }

    private void UpdateRestartSchedule()
    {
        if (_isInitializing || SelectedComputerRestartOption is null)
        {
            return;
        }

        ComputerRestartSettings schedule = _scheduleComputerRestartUseCase.UpdateSchedule(SelectedComputerRestartOption.Days, ComputerRestartClockTime);

        UpdateRestartUiState(schedule);
    }

    private void UpdateRestartUiState(ComputerRestartSettings schedule)
    {
        IsRestartSliderVisible = schedule.IsEnabled;

        if (schedule.IsEnabled is false || schedule.NextRestartDate is not { } nextRestart)
        {
            RestartStatusText = _localization.RetrieveString(KeyRestartStatusNone);
            return;
        }

        RestartStatusText = string.Format(
            CultureInfo.CurrentCulture,
            _localization.RetrieveString(KeyRestartStatusScheduled),
            nextRestart.ToString("d", CultureInfo.CurrentCulture),
            nextRestart.ToString("HH", CultureInfo.InvariantCulture));
    }

}
