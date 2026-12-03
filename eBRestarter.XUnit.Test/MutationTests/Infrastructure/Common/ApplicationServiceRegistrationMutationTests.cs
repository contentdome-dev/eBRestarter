using Microsoft.Extensions.DependencyInjection;
using Shouldly;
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
using eBRestarter.Infrastructure.Common.BehavioralComponents.Extensions.DependencyInjection;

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
        { typeof(ICacheDeletionIntervalValidator), typeof(CacheDeletionIntervalValidator), ServiceLifetime.Singleton },
    };

    [Theory]
    [MemberData(nameof(ExpectedRegistrations))]
    public void AddApplicationServices_ShouldRegisterTheImplementation(Type serviceType, Type implementationType, ServiceLifetime lifetime)
    {
        var services = new ServiceCollection();

        services.AddApplicationServices();

        var descriptor = services.Where(candidate => candidate.ServiceType == serviceType).ShouldHaveSingleItem();
        descriptor.ImplementationType.ShouldBe(implementationType);
        descriptor.Lifetime.ShouldBe(lifetime);
    }

    [Fact]
    public void AddApplicationServices_ShouldReturnTheSameCollection()
    {
        var services = new ServiceCollection();

        var result = services.AddApplicationServices();

        result.ShouldBeSameAs(services);
    }
}
