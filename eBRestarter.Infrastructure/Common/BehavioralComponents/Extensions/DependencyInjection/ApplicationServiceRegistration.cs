using Microsoft.Extensions.DependencyInjection;
using eBRestarter.Application.Api.Ports.Inbound;
using eBRestarter.Application.AutoLogon.UseCases;
using eBRestarter.Application.Browsers.BehavioralComponents.Services;
using eBRestarter.Application.Browsers.Ports.Inbound;
using eBRestarter.Application.Browsers.UseCases;
using eBRestarter.Application.Cleanup.UseCases;
using eBRestarter.Application.ComputerRestart.BehavioralComponents.Services;
using eBRestarter.Application.ComputerRestart.Ports.Inbound;
using eBRestarter.Application.ComputerRestart.UseCases;
using eBRestarter.Application.RestartCycle.BehavioralComponents.Handlers;
using eBRestarter.Application.RestartCycle.BehavioralComponents.Services;
using eBRestarter.Application.RestartCycle.Ports.Inbound;
using eBRestarter.Application.Settings.BehavioralComponents.Providers;
using eBRestarter.Application.Settings.BehavioralComponents.Services;
using eBRestarter.Application.Settings.Ports.Inbound;
using eBRestarter.Application.Settings.UseCases;
using eBRestarter.Application.SystemInfo.BehavioralComponents.Providers;
using eBRestarter.Application.SystemInfo.Ports.Inbound;
using eBRestarter.Application.Update.UseCases;
using eBRestarter.Domain.Services;
using eBRestarter.Application.Api.BehavioralComponents.Services;
using eBRestarter.Application.RestartCycle.BehavioralComponents.Handlers.Interfaces;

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
        services.AddSingleton<IInboundPortRestarterCycleService, RestarterCycleService>();
        services.AddSingleton<IInboundPortComputerRestartService, ComputerRestartService>();
        services.AddSingleton<ConfigureAutoLogonUseCase>();
        services.AddSingleton<ToggleAppAutoStartUseCase>();
        services.AddTransient<ToggleEdgeStartupBoostUseCase>();
        services.AddSingleton<ManageApplicationUpdatesUseCase>();
        services.AddSingleton<DownloadBrowserUseCase>();
        services.AddSingleton<ScheduleBrowserCleanupUseCase>();
        services.AddSingleton<IInboundPortEVisitorAccountService, EVisitorAccountService>();

        return services;
    }
}
