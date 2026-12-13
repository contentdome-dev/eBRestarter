using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;
using eBRestarter.Application.Browsers.Ports.Inbound;
using eBRestarter.Application.Common.Attributes;
using eBRestarter.Application.Common.ObjectArchetypes.Constants;
using eBRestarter.Application.RestartCycle.ObjectArchetypes.DTOs;
using eBRestarter.Application.RestartCycle.ObjectArchetypes.Enums;
using eBRestarter.Application.RestartCycle.Ports.Inbound;
using eBRestarter.Application.Settings.Ports.Inbound;
using eBRestarter.Presentation.BehavioralComponents.Extensions;
using eBRestarter.Presentation.BehavioralComponents.Providers.Interfaces;
using eBRestarter.Presentation.BehavioralComponents.Services.Interfaces;
using eBRestarter.Presentation.ObjectArchetypes.Enums;
using eBRestarter.Domain.ValueObjects;
using eBRestarter.Application.Browsers.ObjectArchetypes.Models;

namespace eBRestarter.Presentation.UIStateComponents.ViewModels.Components;

/// <summary>
/// Start/stop of the restarter cycle, its status and the progress of the current phase.
/// </summary>
public sealed partial class ViewModelRestartTask : ObservableObject, IDisposable
{
    private static readonly TimeSpan BrowserInstallCheckInterval = TimeSpan.FromSeconds(5);

    private const double CompletePhaseProgress = 100;
    private const string FallbackPlaceholder = "-";
    private const string KeyActivated = "Activate";
    private const string KeyCleanupDue = "Browser_CleanupDue";
    private const string KeyDisabled = "Disabled";
    private const string KeyNextDeleteDateFormat = "Browser_NextDeleteDate_Format";
    private const string KeyNextDeletionProcess = "NextDeletionProcess";
    private const string KeyNoticeBrowserClosed = "Task_NoticeBrowserClosed";
    private const string KeyNoticeBrowserStartFailed = "Task_NoticeBrowserStartFailed";
    private const string KeyNoticeCleanupFailed = "Task_NoticeCleanupFailed";
    private const string KeyNoticeFaulted = "Task_NoticeFaulted";
    private const string KeyNoticeInvalidSettings = "Task_NoticeInvalidSettings";
    private const string KeyStateActive = "Task_StateActive";
    private const string KeyStateError = "Task_StateError";
    private const string KeyStateNotice = "Task_StateNotice";
    private const string KeyStateStopped = "Task_StateStopped";
    private const string KeyStatusCleaning = "Task_StatusCleaning";
    private const string KeyStatusReady = "Task_StatusReady";
    private const string KeyStatusRestartIn = "Task_StatusRestartIn";
    private const string KeyStatusRunning = "Task_StatusRunning";
    private const string KeyStatusStartIn = "Task_StatusStartIn";
    private const string KeyStatusStopped = "Task_StatusStopped";
    private const string KeyTaskDefaultBrowser = "Task_DefaultBrowser";
    private const string KeyTaskNoUsernameFound = "Task_NoUsernameFound";
    private const string KeyTaskUsername = "Task_Username";

    private readonly IInboundPortBrowserCatalog _browserCatalog;
    private readonly IDialogService _dialogService;
    private readonly ILocalizationProvider _localization;
    private readonly ILogger<ViewModelRestartTask> _logger;
    private readonly IInboundPortRestarterCycleService _restarterCycleService;
    private readonly IInboundPortRestartTaskDisplayStateHandler _displayStateHandler;
    private readonly IInboundPortSettingsStore _settingsStore;
    private readonly IUiDispatcher _uiDispatcher;
    private readonly IUiTimer _browserCheckTimer;

    private volatile bool _disposed;
    private int _browserCheckInFlight;
    private CycleNotice _notice;
    private CycleNotice _phaseNotice;
    private RestartTaskState _phaseState;
    private int _phaseTotalSeconds;

    public ViewModelRestartTask(
        IInboundPortBrowserCatalog browserCatalog,
        IDialogService dialogService,
        ILocalizationProvider localization,
        ILogger<ViewModelRestartTask> logger,
        IInboundPortRestarterCycleService restarterCycleService,
        IInboundPortRestartTaskDisplayStateHandler displayStateHandler,
        IInboundPortSettingsStore settingsStore,
        IUiDispatcher uiDispatcher)
    {
        _browserCatalog = browserCatalog;
        _dialogService = dialogService;
        _localization = localization;
        _logger = logger;
        _restarterCycleService = restarterCycleService;
        _displayStateHandler = displayStateHandler;
        _settingsStore = settingsStore;
        _uiDispatcher = uiDispatcher;

        ChosenBrowser = _localization.RetrieveString(KeyTaskDefaultBrowser);
        StatusInfoText = _localization.RetrieveString(KeyStatusReady);

        ApplyDisplayState();
        UpdateStatus();

        _restarterCycleService.ProgressChanged += OnCycleProgressChanged;
        _settingsStore.Changed += OnSettingsChanged;

        if (_settingsStore.Current.Browser.StartBrowserWithProgrammStart)
        {
            IsActive = true;
            StartCycle();
        }

        _browserCheckTimer = _uiDispatcher.CreateTimer(BrowserInstallCheckInterval);
        _browserCheckTimer.Tick += OnBrowserCheckTimerTick;
        _browserCheckTimer.Start();

        CheckInstalledBrowsersAsync().Forget(_logger, nameof(CheckInstalledBrowsersAsync));
    }

    [ObservableProperty] public partial string ChosenBrowser { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CleanupSeverity))]
    public partial bool DeleteBrowserContentIsActive { get; set; }

    [ObservableProperty] public partial string DeleteIsActivatedMessage { get; set; } = FallbackPlaceholder;
    [ObservableProperty] public partial bool HasInstalledBrowsers { get; set; } = true;
    [ObservableProperty] public partial bool IsActive { get; set; }
    [ObservableProperty] public partial string? NextDeletionProcessDateMessage { get; set; }
    [ObservableProperty] public partial string? NextDeletionProcessMessage { get; set; }

    /// <summary>
    /// Elapsed part of the current phase (countdown or cleanup) in percent.
    /// </summary>
    [ObservableProperty] public partial double PhaseProgress { get; set; }

    [ObservableProperty] public partial int SecondsRemaining { get; set; }
    [ObservableProperty] public partial string StatusInfoText { get; set; }

    /// <summary>
    /// Short label for <see cref="StatusSeverity"/>, for example "Active".
    /// </summary>
    [ObservableProperty] public partial string StatusLabel { get; set; } = FallbackPlaceholder;

    /// <summary>
    /// Running (success), a notice of the cycle (warning), a fault (error) or stopped (informational).
    /// </summary>
    [ObservableProperty] public partial NoticeSeverity StatusSeverity { get; set; }

    [ObservableProperty] public partial string Username { get; set; } = FallbackPlaceholder;

    public NoticeSeverity CleanupSeverity => DeleteBrowserContentIsActive ? NoticeSeverity.Success : NoticeSeverity.Informational;

    [RelayCommand]
    private async Task ExecuteStartTimerSchedulerAsync(bool? isChecked)
    {
        if (string.IsNullOrEmpty(_settingsStore.Current.Username))
        {
            IsActive = false;
            await _dialogService.ShowMessageAsync(
                _localization.RetrieveString(KeyTaskUsername),
                _localization.RetrieveString(KeyTaskNoUsernameFound),
                DialogIcon.Error);
            return;
        }

        IsActive = isChecked ?? false;

        if (IsActive)
        {
            StartCycle();
        }
        else
        {
            _restarterCycleService.StopAsync().Forget(_logger, nameof(IInboundPortRestarterCycleService.StopAsync));
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _browserCheckTimer.Stop();
        _browserCheckTimer.Tick -= OnBrowserCheckTimerTick;
        _restarterCycleService.ProgressChanged -= OnCycleProgressChanged;
        _settingsStore.Changed -= OnSettingsChanged;
    }

    private void StartCycle()
    {
        _restarterCycleService.StartAsync().Forget(_logger, nameof(IInboundPortRestarterCycleService.StartAsync));
    }

    private void ApplyDisplayState()
    {
        RestartTaskDisplayState state = _displayStateHandler.RetrieveCurrentState();

        Username = string.IsNullOrEmpty(state.Username) ? FallbackPlaceholder : state.Username;

        if (string.IsNullOrEmpty(state.SelectedBrowser))
        {
            ChosenBrowser = _localization.RetrieveString(KeyTaskDefaultBrowser);
        }
        else
        {
            ChosenBrowser = state.SelectedBrowser;
        }

        DeleteBrowserContentIsActive = state.IsCleanupActive;

        if (state.IsCleanupActive && state.NextCleanupDate is { } nextCleanupDate)
        {
            DeleteIsActivatedMessage = _localization.RetrieveString(KeyActivated);
            NextDeletionProcessMessage = _localization.RetrieveString(KeyNextDeletionProcess);

            if (state.IsCleanupDue)
            {
                NextDeletionProcessDateMessage = _localization.RetrieveString(KeyCleanupDue);
            }
            else
            {
                string dateFormat = _localization.RetrieveString(KeyNextDeleteDateFormat);
                NextDeletionProcessDateMessage = string.Format(CultureInfo.CurrentCulture, dateFormat, nextCleanupDate);
            }
        }
        else
        {
            DeleteIsActivatedMessage = _localization.RetrieveString(KeyDisabled);
            NextDeletionProcessMessage = string.Empty;
            NextDeletionProcessDateMessage = string.Empty;
        }
    }

    private void OnSettingsChanged(object? sender, AppConfig config)
    {
        if (!_disposed)
        {
            _uiDispatcher.TryEnqueue(ApplyDisplayState);
        }
    }

    private void OnCycleProgressChanged(object? sender, RestarterCycleProgress progress)
    {
        _uiDispatcher.TryEnqueue(() =>
        {
            _notice = progress.Notice;
            SecondsRemaining = progress.SecondsRemaining;
            StatusInfoText = FormatStatus(progress);
            PhaseProgress = CalculatePhaseProgress(progress);

            if (progress.State == RestartTaskState.Idle && IsActive)
            {
                IsActive = false;
            }

            UpdateStatus();
        });
    }

    partial void OnIsActiveChanged(bool value)
    {
        UpdateStatus();
    }

    private void UpdateStatus()
    {
        (NoticeSeverity severity, string? labelKey) = (_notice, IsActive) switch
        {
            (CycleNotice.Faulted, _) => (NoticeSeverity.Error, KeyStateError),
            (not CycleNotice.None, _) => (NoticeSeverity.Warning, KeyStateNotice),
            (_, true) => (NoticeSeverity.Success, KeyStateActive),
            _ => (NoticeSeverity.Informational, KeyStateStopped),
        };

        StatusSeverity = severity;
        StatusLabel = _localization.RetrieveString(labelKey);
    }

    /// <summary>
    /// The cycle only reports the remaining seconds, so the length of a phase is the first value it reports for it.
    /// </summary>
    private double CalculatePhaseProgress(RestarterCycleProgress progress)
    {
        if (progress.State == RestartTaskState.Cleaning)
        {
            if (progress.CleanupTotalSteps <= 0)
            {
                return 0;
            }

            return CompletePhaseProgress * progress.CleanupCompletedSteps / progress.CleanupTotalSteps;
        }

        bool startsNewPhase = progress.State != _phaseState
            || progress.Notice != _phaseNotice
            || progress.SecondsRemaining > _phaseTotalSeconds;

        if (startsNewPhase)
        {
            _phaseState = progress.State;
            _phaseNotice = progress.Notice;
            _phaseTotalSeconds = progress.SecondsRemaining;
        }

        if (_phaseTotalSeconds <= 0)
        {
            return 0;
        }

        return CompletePhaseProgress * (_phaseTotalSeconds - progress.SecondsRemaining) / _phaseTotalSeconds;
    }

    private string FormatStatus(RestarterCycleProgress progress)
    {
        string? noticeKey = progress.Notice switch
        {
            CycleNotice.InvalidSettings => KeyNoticeInvalidSettings,
            CycleNotice.BrowserStartFailed => KeyNoticeBrowserStartFailed,
            CycleNotice.BrowserClosedUnexpectedly => KeyNoticeBrowserClosed,
            CycleNotice.CleanupFailed => KeyNoticeCleanupFailed,
            CycleNotice.Faulted => KeyNoticeFaulted,
            _ => null,
        };

        if (noticeKey is not null)
        {
            return Format(noticeKey, progress.SecondsRemaining);
        }

        return progress.State switch
        {
            RestartTaskState.InitialDelay => Format(KeyStatusStartIn, progress.SecondsRemaining),
            RestartTaskState.Running => _localization.RetrieveString(KeyStatusRunning),
            RestartTaskState.Cooldown => Format(KeyStatusRestartIn, progress.SecondsRemaining),
            RestartTaskState.Cleaning => Format(KeyStatusCleaning, progress.CleanupCompletedSteps, progress.CleanupTotalSteps),
            _ => _localization.RetrieveString(KeyStatusStopped),
        };
    }

    private string Format(string key, params object[] arguments)
    {
        return string.Format(CultureInfo.CurrentCulture, _localization.RetrieveString(key), arguments);
    }

    private async Task CheckInstalledBrowsersAsync()
    {
        IReadOnlyList<BrowserInfo> browsers = await _browserCatalog.FindBrowsersAsync().ConfigureAwait(false);
        bool hasInstalledBrowsers = browsers.Any(browser => browser.IsInstalled);

        _uiDispatcher.TryEnqueue(() =>
        {
            if (HasInstalledBrowsers == hasInstalledBrowsers)
            {
                return;
            }

            HasInstalledBrowsers = hasInstalledBrowsers;

            if (!hasInstalledBrowsers && IsActive)
            {
                IsActive = false;
                _restarterCycleService.StopAsync().Forget(_logger, nameof(IInboundPortRestarterCycleService.StopAsync));
            }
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
            LogInstalledBrowsersRefreshFailed(exception);
        }
        finally
        {
            Volatile.Write(ref _browserCheckInFlight, 0);
        }
    }

    [LoggerMessage(
        EventId = LogEventIds.Browser.BrowserProfileDiscoveryFailed,
        Level = LogLevel.Error,
        Message = "Refreshing the list of installed browsers failed.")]
    private partial void LogInstalledBrowsersRefreshFailed(Exception exception);
}
