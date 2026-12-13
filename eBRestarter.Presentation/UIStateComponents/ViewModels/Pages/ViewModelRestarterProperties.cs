using System.Collections.ObjectModel;
using System.Diagnostics.CodeAnalysis;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;
using eBRestarter.Application.Browsers.Ports.Inbound;
using eBRestarter.Application.Cleanup.ObjectArchetypes.DTOs;
using eBRestarter.Application.Cleanup.UseCases;
using eBRestarter.Application.Common.Attributes;
using eBRestarter.Application.Common.ObjectArchetypes.Constants;
using eBRestarter.Application.Settings.Ports.Inbound;
using eBRestarter.Domain.Policies;
using eBRestarter.Presentation.BehavioralComponents.Extensions;
using eBRestarter.Presentation.BehavioralComponents.Providers.Interfaces;
using eBRestarter.Presentation.BehavioralComponents.Services.Interfaces;
using eBRestarter.Presentation.ObjectArchetypes.Constants;
using eBRestarter.Presentation.ObjectArchetypes.DTOs.Options;
using eBRestarter.Domain.ValueObjects;
using eBRestarter.Application.Browsers.ObjectArchetypes.Models;

namespace eBRestarter.Presentation.UIStateComponents.ViewModels.Pages;

/// <summary>
/// Restarter settings: username, runtime, pause, browser watchdog and the cleanup schedule.
/// </summary>
public sealed partial class ViewModelRestarterProperties : ObservableObject, IDisposable
{
    public const int BrowserRuntimeHoursMinimum = 1;
    public const int BrowserRuntimeHoursMaximum = 12;
    public const int RuntimePauseSecondsMinimum = 20;
    public const int RuntimePauseSecondsMaximum = 60;

    private static readonly TimeSpan BrowserInstallCheckInterval = TimeSpan.FromSeconds(5);

    private readonly IInboundPortBrowserCatalog _browserCatalog;
    private readonly IDialogService _dialogService;
    private readonly ILogger<ViewModelRestarterProperties> _logger;
    private readonly ScheduleBrowserCleanupUseCase _scheduleBrowserCleanupUseCase;
    private readonly IInboundPortSettingsStore _settingsStore;
    private readonly IUiDispatcher _uiDispatcher;
    private readonly IUrlLauncher _urlLauncher;
    private readonly IUiTimer _browserCheckTimer;

    private volatile bool _disposed;
    private int _browserCheckInFlight;
    private readonly bool _isInitializing = true;

    public ViewModelRestarterProperties(
        IInboundPortBrowserCatalog browserCatalog,
        IDialogService dialogService,
        ILogger<ViewModelRestarterProperties> logger,
        ScheduleBrowserCleanupUseCase scheduleBrowserCleanupUseCase,
        IInboundPortSettingsStore settingsStore,
        IUIOptionsProvider uiOptionsProvider,
        IUiDispatcher uiDispatcher,
        IUrlLauncher urlLauncher)
    {
        _browserCatalog = browserCatalog;
        _dialogService = dialogService;
        _logger = logger;
        _scheduleBrowserCleanupUseCase = scheduleBrowserCleanupUseCase;
        _settingsStore = settingsStore;
        _uiDispatcher = uiDispatcher;
        _urlLauncher = urlLauncher;

        BrowserDeleteCacheOptionList = new ReadOnlyCollection<BrowserCacheDeleteOption>([.. uiOptionsProvider.GetBrowserCacheOptions()]);
        if (BrowserDeleteCacheOptionList.Count == 0)
        {
            throw new InvalidOperationException(
                $"{nameof(ViewModelRestarterProperties)} requires at least one entry from {nameof(IUIOptionsProvider.GetBrowserCacheOptions)}.");
        }

        SavedUsername = _settingsStore.Current.Username;

        BrowserSettings browser = _settingsStore.Current.Browser;
        RuntimePauseSeconds = browser.RuntimePauseSeconds;
        RuntimeHours = browser.RuntimeHours;
        StartBrowserWithProgramStart = browser.StartBrowserWithProgrammStart;
        CheckBrowserIsAliveIsOn = browser.CheckBrowserAliveRoutine;
        BrowserCacheDeleteOption? matchingCleanupOption = BrowserDeleteCacheOptionList.FirstOrDefault(option => option.Days == browser.DeleteBrowserCacheIntervalDays);
        SelectedDeleteBrowserCacheOption = matchingCleanupOption ?? BrowserDeleteCacheOptionList[0];

        _isInitializing = false;

        _settingsStore.Changed += OnSettingsChanged;

        _browserCheckTimer = _uiDispatcher.CreateTimer(BrowserInstallCheckInterval);
        _browserCheckTimer.Tick += OnBrowserCheckTimerTick;
        _browserCheckTimer.Start();

        CheckInstalledBrowsersAsync().Forget(_logger, nameof(CheckInstalledBrowsersAsync));
    }

    [SuppressMessage("Performance", "CA1822:Mark members as static", Justification = "Bound via WinUI x:Bind on the ViewModel instance.")]
    public int BrowserRuntimeHoursMax
    {
        get
        {
            return BrowserRuntimeHoursMaximum;
        }
    }

    [SuppressMessage("Performance", "CA1822:Mark members as static", Justification = "Bound via WinUI x:Bind on the ViewModel instance.")]
    public int BrowserRuntimeHoursMin => BrowserRuntimeHoursMinimum;

    [SuppressMessage("Performance", "CA1822:Mark members as static", Justification = "Bound via WinUI x:Bind on the ViewModel instance.")]
    public int RuntimePauseSecondsMax => RuntimePauseSecondsMaximum;

    [SuppressMessage("Performance", "CA1822:Mark members as static", Justification = "Bound via WinUI x:Bind on the ViewModel instance.")]
    public int RuntimePauseSecondsMin => RuntimePauseSecondsMinimum;

    public ReadOnlyCollection<BrowserCacheDeleteOption> BrowserDeleteCacheOptionList { get; }

    /// <summary>
    /// How many of the two automations (start with the program, detect a closed browser) are on.
    /// </summary>
    public int ActiveAutomationCount
    {
        get
        {
            int count = 0;

            if (StartBrowserWithProgramStart)
            {
                count++;
            }

            if (CheckBrowserIsAliveIsOn)
            {
                count++;
            }

            return count;
        }
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ActiveAutomationCount))]
    public partial bool CheckBrowserIsAliveIsOn { get; set; }

    [ObservableProperty] public partial bool DeleteBrowserContentCommandIsEnabled { get; set; } = true;
    [ObservableProperty] public partial bool InstallEVisitorAddOnCommandIsEnabled { get; set; } = true;
    [ObservableProperty] public partial bool IsNoBrowserInstalledSectionVisible { get; set; }
    [ObservableProperty] public partial int RuntimeHours { get; set; }
    [ObservableProperty] public partial int RuntimePauseSeconds { get; set; }
    public bool HasSavedUsername => !string.IsNullOrWhiteSpace(SavedUsername);

    /// <summary>
    /// The eBesucher username stored in the settings; <see cref="Username"/> is the input for a new one.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasSavedUsername))]
    public partial string SavedUsername { get; set; } = string.Empty;

    [ObservableProperty] public partial BrowserCacheDeleteOption SelectedDeleteBrowserCacheOption { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ActiveAutomationCount))]
    public partial bool StartBrowserWithProgramStart { get; set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(AddEVisitorUsernameCommand))]
    public partial string Username { get; set; } = string.Empty;

    partial void OnCheckBrowserIsAliveIsOnChanged(bool value)
    {
        UpdateBrowserSettings(browser => browser with { CheckBrowserAliveRoutine = value });
    }

    partial void OnStartBrowserWithProgramStartChanged(bool value)
    {
        UpdateBrowserSettings(browser => browser with { StartBrowserWithProgrammStart = value });
    }

    partial void OnRuntimeHoursChanged(int value)
    {
        int clamped = Math.Clamp(value, BrowserRuntimeHoursMinimum, BrowserRuntimeHoursMaximum);
        if (value != clamped)
        {
            RuntimeHours = clamped;
            return;
        }

        UpdateBrowserSettings(browser => browser with { RuntimeHours = value });
    }

    partial void OnRuntimePauseSecondsChanged(int value)
    {
        int clamped = Math.Clamp(value, RuntimePauseSecondsMinimum, RuntimePauseSecondsMaximum);
        if (value != clamped)
        {
            RuntimePauseSeconds = clamped;
            return;
        }

        UpdateBrowserSettings(browser => browser with { RuntimePauseSeconds = value });
    }

    partial void OnSelectedDeleteBrowserCacheOptionChanged(BrowserCacheDeleteOption value)
    {
        if (value is null || _isInitializing)
        {
            return;
        }

        _scheduleBrowserCleanupUseCase.UpdateSchedule(new ScheduleBrowserCleanupRequest(value.Days));
    }

    [RelayCommand(CanExecute = nameof(CanAddUsername))]
    private void AddEVisitorUsername()
    {
        string username = Username;
        _settingsStore.Update(config => config with { Username = username });
        SavedUsername = username;
        Username = string.Empty;
    }

    [RelayCommand]
    private Task OpenStartupBoostDialogAsync() => _dialogService.ShowTurnOffEdgeStartupBoostDialogAsync();

    [RelayCommand]
    public void RegisterToEVisitor()
    {
        _urlLauncher.OpenUrl(PresentationLinks.EVisitorRegistration);
    }

    [RelayCommand]
    private Task ShowBrowserDeleteContentAsync() => _dialogService.ShowDeleteBrowserContentDialogAsync();

    [RelayCommand]
    private Task ShowInstallAddOnDialogAsync() => _dialogService.ShowInstallAddOnDialogAsync();

    [RelayCommand]
    private Task ShowInstallAddOnInfoDialogAsync() => _dialogService.ShowInstallAddOnInfoDialogAsync();

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _browserCheckTimer.Stop();
        _browserCheckTimer.Tick -= OnBrowserCheckTimerTick;
        _settingsStore.Changed -= OnSettingsChanged;
    }

    private bool CanAddUsername() => EVisitorUsernamePolicy.IsValid(Username);

    private void OnSettingsChanged(object? sender, AppConfig config)
    {
        if (_disposed)
        {
            return;
        }

        // Read the latest settings on the UI thread: two changes on different threads can raise their events in the
        // opposite order, so the snapshot of this event may already be outdated.
        _uiDispatcher.TryEnqueue(() => SavedUsername = _settingsStore.Current.Username);
    }

    private void UpdateBrowserSettings(Func<BrowserSettings, BrowserSettings> change)
    {
        if (_isInitializing)
        {
            return;
        }

        _settingsStore.Update(config =>
        {
            BrowserSettings updatedBrowser = change(config.Browser);

            return config with
            {
                Browser = updatedBrowser
            };
        });
    }

    private async Task CheckInstalledBrowsersAsync()
    {
        IReadOnlyList<BrowserInfo> browsers = await _browserCatalog.FindBrowsersAsync().ConfigureAwait(false);
        bool hasInstalledBrowsers = browsers.Any(browser => browser.IsInstalled);

        _uiDispatcher.TryEnqueue(() =>
        {
            IsNoBrowserInstalledSectionVisible = !hasInstalledBrowsers;
            DeleteBrowserContentCommandIsEnabled = hasInstalledBrowsers;
            InstallEVisitorAddOnCommandIsEnabled = hasInstalledBrowsers;
        });
    }

    [ExceptionBoundary(ExceptionBoundaryKind.ThreadRoot, Justification = "Async void timer tick boundary for periodic browser check.")]
    private async void OnBrowserCheckTimerTick(object? sender, EventArgs eventArgs)
    {
        if (_disposed || Interlocked.Exchange(ref _browserCheckInFlight, 1) == 1)
        {
            return;
        }

        try
        {
            await CheckInstalledBrowsersAsync().ConfigureAwait(false);
        }
        catch (Exception exception)
        {
            LogBrowserDiscoveryFailed(exception);
        }
        finally
        {
            Volatile.Write(ref _browserCheckInFlight, 0);
        }
    }

    [LoggerMessage(
        EventId = LogEventIds.Browser.BrowserProfileDiscoveryFailed,
        Level = LogLevel.Error,
        Message = "Checking for installed browsers failed.")]
    private partial void LogBrowserDiscoveryFailed(Exception exception);
}
