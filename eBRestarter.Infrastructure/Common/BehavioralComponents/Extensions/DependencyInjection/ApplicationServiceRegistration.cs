using Microsoft.Extensions.DependencyInjection;
using eBRestarter.Core.Application.Api.BehavioralComponents.Services;
using eBRestarter.Core.Application.Api.Ports.Inbound;
using eBRestarter.Core.Application.AutoLogon.UseCases;
using eBRestarter.Core.Application.Browsers.BehavioralComponents.Services;
using eBRestarter.Core.Application.Browsers.Ports.Inbound;
using eBRestarter.Core.Application.Browsers.UseCases;
using eBRestarter.Core.Application.Cleanup.UseCases;
using eBRestarter.Core.Application.ComputerRestart.BehavioralComponents.Services;
using eBRestarter.Core.Application.ComputerRestart.Ports.Inbound;
using eBRestarter.Core.Application.ComputerRestart.UseCases;
using eBRestarter.Core.Application.RestartCycle.BehavioralComponents.Handlers;
using eBRestarter.Core.Application.RestartCycle.BehavioralComponents.Services;
using eBRestarter.Core.Application.RestartCycle.Ports.Inbound;
using eBRestarter.Core.Application.Settings.BehavioralComponents.Providers;
using eBRestarter.Core.Application.Settings.BehavioralComponents.Services;
using eBRestarter.Core.Application.Settings.Ports.Inbound;
using eBRestarter.Core.Application.Settings.UseCases;
using eBRestarter.Core.Application.SystemInfo.BehavioralComponents.Providers;
using eBRestarter.Core.Application.SystemInfo.Ports.Inbound;
using eBRestarter.Core.Application.Update.UseCases;
using eBRestarter.Core.Domain.Services;
using eBRestarter.Core.Domain.Validators;

namespace eBRestarter.Infrastructure.Common.BehavioralComponents.Extensions.DependencyInjection;

public static class ApplicationServiceRegistration
{
    public static IServiceCollection AddApplicationServices(this IServiceCollection services)
    {
        services.AddSingleton<IInboundPortSettingsStore, SettingsStoreService>();

        services.AddSingleton<IDelayPhaseHandler, DelayPhaseHandler>();
        services.AddSingleton<IRunBrowserPhaseHandler, RunBrowserPhaseHandler>();

        services.AddSingleton<IBrowserCleanupScheduleService, BrowserCleanupScheduleService>();

        services.AddSingleton<IInboundPortStartupConfigProvider, StartupConfigProvider>();
        services.AddSingleton<IInboundPortRestartTaskDisplayStateHandler, RestartTaskDisplayStateHandler>();
        services.AddSingleton<IInboundPortSystemInformationProvider, SystemInformationProvider>();
        services.AddSingleton<IInboundPortNetworkInfoProvider, NetworkInfoProvider>();
        services.AddSingleton<IInboundPortBrowserCatalog, BrowserCatalogService>();
        services.AddSingleton<IInboundPortTabRestarterExtensionService, TabRestarterExtensionService>();
        services.AddSingleton<OpenSettingsFolderUseCase>();
        services.AddSingleton<ScheduleComputerRestartUseCase>();

        services.AddSingleton<DeleteBrowserContentUseCase>();
        services.AddTransient<InitializeBrowserCleanupUseCase>();
        services.AddSingleton<IInboundPortRestarterCycleService, RestarterCycleService>();
        services.AddSingleton<IInboundPortComputerRestartService, ComputerRestartService>();
        services.AddSingleton<ConfigureAutoLogonUseCase>();
        services.AddSingleton<ToggleAppAutoStartUseCase>();
        services.AddTransient<ToggleEdgeStartupBoostUseCase>();
        services.AddSingleton<ManageApplicationUpdatesUseCase>();
        services.AddSingleton<DownloadBrowserUseCase>();
        services.AddSingleton<ScheduleBrowserCleanupUseCase>();
        services.AddSingleton<IInboundPortEVisitorAccountService, EVisitorAccountService>();

        services.AddSingleton<ICacheDeletionIntervalValidator, CacheDeletionIntervalValidator>();

        return services;
    }
}
