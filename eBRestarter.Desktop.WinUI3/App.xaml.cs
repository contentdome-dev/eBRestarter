using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.Windows.Globalization;
using System;
using System.Globalization;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using eBRestarter.Application.Common.Attributes;
using eBRestarter.Application.Common.ObjectArchetypes.Constants;
using eBRestarter.Application.ComputerRestart.Ports.Inbound;
using eBRestarter.Application.Settings.ObjectArchetypes.DTOs;
using eBRestarter.Application.Settings.Ports.Inbound;
using eBRestarter.Desktop.WinUI3.BehavioralComponents.Extensions.DependencyInjection;
using eBRestarter.Desktop.WinUI3.BehavioralComponents.Handlers;
using eBRestarter.Desktop.WinUI3.BehavioralComponents.Helpers;
using eBRestarter.Desktop.WinUI3.BehavioralComponents.Helpers.Interfaces;
using eBRestarter.Desktop.WinUI3.BehavioralComponents.Providers;
using eBRestarter.Desktop.WinUI3.BehavioralComponents.Providers.Interfaces;
using eBRestarter.Desktop.WinUI3.BehavioralComponents.Services;
using eBRestarter.Desktop.WinUI3.BehavioralComponents.Wrappers;
using eBRestarter.Infrastructure.Common.BehavioralComponents.Extensions.DependencyInjection;
using eBRestarter.Presentation.BehavioralComponents.Handlers;
using eBRestarter.Presentation.BehavioralComponents.Handlers.Interfaces;
using eBRestarter.Presentation.BehavioralComponents.Helpers;
using eBRestarter.Presentation.BehavioralComponents.Providers;
using eBRestarter.Presentation.BehavioralComponents.Providers.Interfaces;
using eBRestarter.Presentation.BehavioralComponents.Services;
using eBRestarter.Presentation.BehavioralComponents.Services.Interfaces;

namespace eBRestarter.Desktop.WinUI3;

public sealed partial class App : Microsoft.UI.Xaml.Application
{
    private const string AppSettingsFileName = "appsettings.json";
    private const string DefaultLanguageCode = "en-US";

    public static IHost? AppHost { get; private set; }

    public static Microsoft.UI.Dispatching.DispatcherQueue? AppDispatcherQueue { get; private set; }

    public static Window? MainWindoweBRestarter { get; private set; }


    public App()
    {
        InitializeComponent();

        AppHost = BuildHost(out Exception? settingsFileError);

        RegisterGlobalExceptionHandlers();

        if (settingsFileError is not null)
        {
            LogSettingsFileUnreadable(AppHost.Services.GetRequiredService<ILogger<App>>(), settingsFileError);
        }
    }

    // A broken appsettings.json (for example after a manual change of the log level) must not stop every start without
    // a trace: the app then starts with the default settings and logs the problem.
    private static IHost BuildHost(out Exception? settingsFileError)
    {
        try
        {
            settingsFileError = null;
            return CreateHostBuilder(useSettingsFile: true).Build();
        }
        catch (InvalidDataException exception)
        {
            settingsFileError = exception;
            return CreateHostBuilder(useSettingsFile: false).Build();
        }
    }


    [ExceptionBoundary(ExceptionBoundaryKind.ProcessEntry, Justification = "Process entry point / launch lifecycle boundary")]
    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        ILogger<App> logger = AppHost!.Services.GetRequiredService<ILogger<App>>();

        // Before the scheduler starts: its first check can already write the settings.
        AppHost.Services.GetRequiredService<UnhandledUiExceptionHandler>().StartReportingFailedSaves();

        StartupDisplayPreferences? launchConfig = null;

        try
        {
            launchConfig = AppHost!.Services.GetRequiredService<IInboundPortStartupConfigProvider>().RetrieveStartupPreferences();

            ApplyLanguage(launchConfig.LanguageCode);
        }
        catch (Exception ex)
        {
            LogStartupConfigurationFailed(logger, ex);

            // Texts, dates and numbers fall back together, not only the texts.
            ApplyLanguage(DefaultLanguageCode);
        }

        bool schedulerStartFailed = false;

        try
        {
            IInboundPortComputerRestartService restartScheduler = AppHost!.Services.GetRequiredService<IInboundPortComputerRestartService>();
            restartScheduler.StartScheduler();
        }
        catch (Exception ex)
        {
            LogSchedulerStartFailed(logger, ex);

            schedulerStartFailed = true;
        }

        MainWindoweBRestarter = AppHost!.Services.GetRequiredService<EBRestarter>();
        AppDispatcherQueue = MainWindoweBRestarter.DispatcherQueue;

        MainWindoweBRestarter.Closed += OnMainWindowClosed;

        try
        {
            IThemeHandler themeService = AppHost!.Services.GetRequiredService<IThemeHandler>();
            string themeToSet = AppThemeHelper.SelectStartupThemeName(launchConfig?.ThemeName);

            themeService.SetTheme(themeToSet);
        }
        catch (Exception ex)
        {
            LogThemeLoadFailed(logger, ex);
        }

        MainWindoweBRestarter.Activate();

        if (schedulerStartFailed)
        {
            AppDispatcherQueue?.TryEnqueue(async () =>
            {
                try
                {
                    await AppHost!.Services.GetRequiredService<SchedulerStartFailureHandler>().ShowAsync();
                }
                catch (Exception dialogEx)
                {
                    LogStartupSchedulerDialogFailed(logger, dialogEx);
                }
            });
        }
    }

    /// <summary>
    /// Shows the main window in front, for example when eBRestarter is started a second time.
    /// </summary>
    internal static void BringMainWindowToFront()
    {
        AppDispatcherQueue?.TryEnqueue(() =>
        {
            if (MainWindoweBRestarter is not { } window)
            {
                return;
            }

            if (window.AppWindow.Presenter is OverlappedPresenter { State: OverlappedPresenterState.Minimized } presenter)
            {
                presenter.Restore();
            }

            window.Activate();
        });
    }

    /// <summary>
    /// Creates a disposable view model owned by a view instead of the root service provider,
    /// so the container does not keep every created instance alive until shutdown.
    /// </summary>
    internal static TViewModel CreateOwnedViewModel<TViewModel>()
        where TViewModel : class
    {
        return ActivatorUtilities.CreateInstance<TViewModel>(AppHost!.Services);
    }

    private static void ApplyLanguage(string languageCode)
    {
        CultureInfo culture = new(languageCode);

        ApplicationLanguages.PrimaryLanguageOverride = languageCode;
        Thread.CurrentThread.CurrentCulture = culture;
        Thread.CurrentThread.CurrentUICulture = culture;
        CultureInfo.DefaultThreadCurrentCulture = culture;
        CultureInfo.DefaultThreadCurrentUICulture = culture;
    }

    private static void RegisterGlobalExceptionHandlers()
    {
        Current.UnhandledException += OnUnhandledException;
        TaskScheduler.UnobservedTaskException += OnUnobservedTaskException;
        AppDomain.CurrentDomain.UnhandledException += OnAppDomainUnhandledException;
    }

    private static void OnUnhandledException(object sender, Microsoft.UI.Xaml.UnhandledExceptionEventArgs args)
    {
        // A failure of the surroundings (a locked settings file, a lost connection) must not end the surf cycle and the
        // restart scheduler along with the window; the handler shows a message instead.
        if (args.Exception is not null
            && AppHost?.Services.GetService<UnhandledUiExceptionHandler>() is { } handler
            && handler.TryHandle(args.Exception))
        {
            args.Handled = true;
            return;
        }

        ILogger<App>? logger = AppHost?.Services.GetService<ILogger<App>>();
        if (logger is not null)
        {
            LogUnhandledUiException(logger, args.Exception);
        }
    }

    private static void OnUnobservedTaskException(object? sender, UnobservedTaskExceptionEventArgs args)
    {
        ILogger<App>? logger = AppHost?.Services.GetService<ILogger<App>>();

        foreach (Exception innerException in args.Exception.Flatten().InnerExceptions)
        {
            if (logger is not null)
            {
                LogUnobservedTaskException(logger, innerException);
            }
        }

        args.SetObserved();
    }

    private static void OnAppDomainUnhandledException(object sender, System.UnhandledExceptionEventArgs args)
    {
        ILogger<App>? logger = AppHost?.Services.GetService<ILogger<App>>();

        if (logger is not null)
        {
            if (args.ExceptionObject is Exception ex)
            {
                LogUnhandledAppDomainException(logger, ex, args.IsTerminating);
            }
            else
            {
                LogUnhandledAppDomainObject(logger, args.ExceptionObject?.ToString(), args.IsTerminating);
            }
        }

        try
        {
            AppHost?.Dispose();
        }
        catch
        {
        }
    }

    private static void OnMainWindowClosed(object sender, WindowEventArgs args)
    {
        ILogger<App>? logger = AppHost?.Services.GetService<ILogger<App>>();

        try
        {
            if (sender is Window closedWindow)
            {
                closedWindow.Closed -= OnMainWindowClosed;
            }

            AppHost?.Dispose();
        }
        catch (Exception ex)
        {
            if (logger is not null)
            {
                LogHostDisposeFailed(logger, ex);
            }
        }
    }


    [LoggerMessage(
        EventId = LogEventIds.UserInterface.StartupConfigurationFailed,
        Level = LogLevel.Warning,
        Message = "Loading the startup configuration failed; falling back to the default language.")]
    private static partial void LogStartupConfigurationFailed(ILogger logger, Exception exception);

    [LoggerMessage(
        EventId = LogEventIds.UserInterface.AppSettingsFileUnreadable,
        Level = LogLevel.Warning,
        Message = "appsettings.json could not be read; the app uses its default settings.")]
    private static partial void LogSettingsFileUnreadable(ILogger logger, Exception exception);

    [LoggerMessage(
        EventId = LogEventIds.UserInterface.SchedulerStartFailed,
        Level = LogLevel.Error,
        Message = "Starting the computer restart scheduler failed; scheduled restarts will not run.")]
    private static partial void LogSchedulerStartFailed(ILogger logger, Exception exception);

    [LoggerMessage(
        EventId = LogEventIds.UserInterface.ThemeLoadFailed,
        Level = LogLevel.Warning,
        Message = "Applying the configured theme failed; the default theme stays active.")]
    private static partial void LogThemeLoadFailed(ILogger logger, Exception exception);

    [LoggerMessage(
        EventId = LogEventIds.UserInterface.ViewModelOperationFailed,
        Level = LogLevel.Error,
        Message = "Displaying the startup scheduler failure dialog failed.")]
    private static partial void LogStartupSchedulerDialogFailed(ILogger logger, Exception exception);

    [LoggerMessage(
        EventId = LogEventIds.UserInterface.UnhandledUiException,
        Level = LogLevel.Critical,
        Message = "Unhandled exception reached the UI thread; the application is terminating.")]
    private static partial void LogUnhandledUiException(ILogger logger, Exception? exception);

    [LoggerMessage(
        EventId = LogEventIds.RestarterCycle.FireAndForgetTaskFaulted,
        Level = LogLevel.Error,
        Message = "A fire-and-forget task faulted and its result was never observed.")]
    private static partial void LogUnobservedTaskException(ILogger logger, Exception exception);

    [LoggerMessage(
        EventId = LogEventIds.UserInterface.UnhandledAppDomainException,
        Level = LogLevel.Critical,
        Message = "Unhandled exception occurred in AppDomain (IsTerminating: {IsTerminating}); the application is terminating.")]
    private static partial void LogUnhandledAppDomainException(ILogger logger, Exception exception, bool isTerminating);

    [LoggerMessage(
        EventId = LogEventIds.UserInterface.UnhandledAppDomainObject,
        Level = LogLevel.Critical,
        Message = "Unhandled non-Exception object occurred in AppDomain: {ExceptionObject} (IsTerminating: {IsTerminating}); the application is terminating.")]
    private static partial void LogUnhandledAppDomainObject(ILogger logger, string? exceptionObject, bool isTerminating);

    [LoggerMessage(
        EventId = LogEventIds.UserInterface.HostDisposeFailed,
        Level = LogLevel.Error,
        Message = "Disposing the application host during shutdown failed.")]
    private static partial void LogHostDisposeFailed(ILogger logger, Exception exception);

    private static IHostBuilder CreateHostBuilder(bool useSettingsFile)
    {
        return Host.CreateDefaultBuilder()
            .ConfigureAppConfiguration((_, cfg) =>
            {
                cfg.Sources.Clear();
                cfg.SetBasePath(AppContext.BaseDirectory);

                // Read once: the log level applies at the start, and a reload of a broken file would end the app.
                if (useSettingsFile)
                {
                    cfg.AddJsonFile(AppSettingsFileName, optional: true, reloadOnChange: false);
                }
            })
            .ConfigureServices((context, services) =>
            {
                services.AddApplicationLogging(context.Configuration);

                services.AddInfrastructureServices();
                services.AddApplicationServices();
                services.AddNavigationService();
                services.AddDialogServiceExtensions();
                services.AddThemeHandler();

                services.AddViewModels();

                services.AddSingleton<ILanguageHandler, LanguageHandler>();
                services.AddSingleton<SchedulerStartFailureHandler>();
                services.AddSingleton<UnhandledUiExceptionHandler>();
                services.AddSingleton<IStringResourceSource, WinUIStringResourceWrapper>();
                services.AddSingleton<ILocalizationProvider, LocalizationProvider>();
                services.AddSingleton<IUIOptionsProvider, UIOptionsProvider>();
                services.AddSingleton<IIconCreditProvider, IconCreditProvider>();
                services.AddSingleton<IUiDispatcher, UiDispatcherService>();
                services.AddSingleton<IClipboardService, ClipboardService>();
                services.AddSingleton<IAppRestarter, AppRestartService>();
                services.AddSingleton<IShellLauncher, ShellLauncherWrapper>();
                services.AddSingleton<IUrlLauncher, UrlLauncherService>();

                services.AddSingleton<IMainWindowProvider, MainWindowProvider>();
                services.AddSingleton<IAppWindowHelper, AppWindowHelper>();
            });
    }
}