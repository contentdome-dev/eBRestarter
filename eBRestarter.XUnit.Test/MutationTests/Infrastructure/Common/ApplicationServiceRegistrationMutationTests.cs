using Microsoft.Extensions.DependencyInjection;
using Shouldly;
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
using eBRestarter.Infrastructure.Common.BehavioralComponents.Extensions.DependencyInjection;
using eBRestarter.Domain.Services;
using eBRestarter.Application.Api.BehavioralComponents.Services;
using eBRestarter.Application.RestartCycle.BehavioralComponents.Handlers.Interfaces;

namespace eBRestarter.XUnit.Test.MutationTests.Infrastructure.Common;

/// <summary>
/// Only inspects the service descriptors: nothing is resolved, so no service is constructed or started.
/// </summary>
[Trait("Category", "Mutation")]
public sealed class ApplicationServiceRegistrationMutationTests
{
    public static TheoryData<Type, Type, ServiceLifetime> ExpectedRegistrations => new()
    {
        { typeof(IInboundPortSettingsStore), typeof(SettingsStoreService), ServiceLifetime.Singleton },
        { typeof(IDelayPhaseHandler), typeof(DelayPhaseHandler), ServiceLifetime.Singleton },
        { typeof(IRunBrowserPhaseHandler), typeof(RunBrowserPhaseHandler), ServiceLifetime.Singleton },
        { typeof(IBrowserCleanupScheduleService), typeof(BrowserCleanupScheduleService), ServiceLifetime.Singleton },
        { typeof(IInboundPortStartupConfigProvider), typeof(StartupConfigProvider), ServiceLifetime.Singleton },
        { typeof(IInboundPortRestartTaskDisplayStateHandler), typeof(RestartTaskDisplayStateHandler), ServiceLifetime.Singleton },
        { typeof(IInboundPortSystemInformationProvider), typeof(SystemInformationProvider), ServiceLifetime.Singleton },
        { typeof(IInboundPortNetworkInfoProvider), typeof(NetworkInfoProvider), ServiceLifetime.Singleton },
        { typeof(IInboundPortBrowserCatalog), typeof(BrowserCatalogService), ServiceLifetime.Singleton },
        { typeof(IInboundPortTabRestarterExtensionService), typeof(TabRestarterExtensionService), ServiceLifetime.Singleton },
        { typeof(OpenSettingsFolderUseCase), typeof(OpenSettingsFolderUseCase), ServiceLifetime.Singleton },
        { typeof(ScheduleComputerRestartUseCase), typeof(ScheduleComputerRestartUseCase), ServiceLifetime.Singleton },
        { typeof(DeleteBrowserContentUseCase), typeof(DeleteBrowserContentUseCase), ServiceLifetime.Singleton },
        { typeof(IInboundPortRestarterCycleService), typeof(RestarterCycleService), ServiceLifetime.Singleton },
        { typeof(IInboundPortComputerRestartService), typeof(ComputerRestartService), ServiceLifetime.Singleton },
        { typeof(ConfigureAutoLogonUseCase), typeof(ConfigureAutoLogonUseCase), ServiceLifetime.Singleton },
        { typeof(ToggleAppAutoStartUseCase), typeof(ToggleAppAutoStartUseCase), ServiceLifetime.Singleton },
        { typeof(ToggleEdgeStartupBoostUseCase), typeof(ToggleEdgeStartupBoostUseCase), ServiceLifetime.Transient },
        { typeof(ManageApplicationUpdatesUseCase), typeof(ManageApplicationUpdatesUseCase), ServiceLifetime.Singleton },
        { typeof(DownloadBrowserUseCase), typeof(DownloadBrowserUseCase), ServiceLifetime.Singleton },
        { typeof(ScheduleBrowserCleanupUseCase), typeof(ScheduleBrowserCleanupUseCase), ServiceLifetime.Singleton },
        { typeof(IInboundPortEVisitorAccountService), typeof(EVisitorAccountService), ServiceLifetime.Singleton },
    };

    [Theory]
    [MemberData(nameof(ExpectedRegistrations))]
    public void AddApplicationServices_ShouldRegisterTheImplementation(Type serviceType, Type implementationType, ServiceLifetime lifetime)
    {
        ServiceCollection services = new();

        services.AddApplicationServices();

        ServiceDescriptor descriptor = services.Where(candidate => candidate.ServiceType == serviceType).ShouldHaveSingleItem();
        descriptor.ImplementationType.ShouldBe(implementationType);
        descriptor.Lifetime.ShouldBe(lifetime);
    }

    [Fact]
    public void AddApplicationServices_ShouldReturnTheSameCollection()
    {
        ServiceCollection services = new();

        IServiceCollection result = services.AddApplicationServices();

        result.ShouldBeSameAs(services);
    }
}
