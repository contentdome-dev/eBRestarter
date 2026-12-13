using System.Threading.RateLimiting;
using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Http;
using Microsoft.Extensions.Options;
using Shouldly;
using eBRestarter.Application.Api.Ports.Outbound;
using eBRestarter.Application.AutoLogon.ObjectArchetypes.DTOs;
using eBRestarter.Application.AutoLogon.Ports.Outbound;
using eBRestarter.Application.Browsers.ObjectArchetypes.Enums;
using eBRestarter.Application.Browsers.Ports.Outbound;
using eBRestarter.Application.Cleanup.ObjectArchetypes.DTOs;
using eBRestarter.Application.Cleanup.Ports.Outbound;
using eBRestarter.Application.Common.Ports.Outbound;
using eBRestarter.Application.Platform.Ports.Outbound;
using eBRestarter.Application.RestartCycle.ObjectArchetypes.DTOs;
using eBRestarter.Application.Settings.Ports.Outbound;
using eBRestarter.Application.SystemInfo.Ports.Outbound;
using eBRestarter.Application.Update.Ports.Outbound;
using eBRestarter.Infrastructure.Api.Adapters.Outbound;
using eBRestarter.Infrastructure.Api.BehavioralComponents.Clients;
using eBRestarter.Infrastructure.AutoLogon.Adapters.Outbound;
using eBRestarter.Infrastructure.AutoLogon.BehavioralComponents.Validators;
using eBRestarter.Infrastructure.AutoLogon.BehavioralComponents.Wrappers;
using eBRestarter.Infrastructure.Browsers.Adapters.Outbound;
using eBRestarter.Infrastructure.Browsers.BehavioralComponents.Services;
using eBRestarter.Infrastructure.Cleanup.Adapters.Outbound;
using eBRestarter.Infrastructure.Cleanup.BehavioralComponents.Validators;
using eBRestarter.Infrastructure.Common.Adapters.Outbound;
using eBRestarter.Infrastructure.Common.BehavioralComponents.Extensions.DependencyInjection;
using eBRestarter.Infrastructure.Platform.Adapters.Outbound;
using eBRestarter.Infrastructure.Platform.BehavioralComponents.Wrappers;
using eBRestarter.Infrastructure.RestartCycle.BehavioralComponents.Validators;
using eBRestarter.Infrastructure.Settings.Adapters.Outbound;
using eBRestarter.Infrastructure.SystemInfo.Adapters.Outbound;
using eBRestarter.Infrastructure.Update.Adapters.Outbound;
using eBRestarter.Infrastructure.AutoLogon.BehavioralComponents.Wrappers.Interfaces;
using eBRestarter.Infrastructure.Browsers.Adapters.Outbound.Chromium;
using eBRestarter.Infrastructure.Browsers.Adapters.Outbound.Gecko;
using eBRestarter.Infrastructure.Browsers.Adapters.Outbound.Factory;
using eBRestarter.Infrastructure.Platform.BehavioralComponents.Wrappers.Interfaces;

namespace eBRestarter.XUnit.Test.MutationTests.Infrastructure.Common;

/// <summary>
/// Most registrations are checked on the service descriptors. Only factory registrations whose services
/// merely store their dependencies are resolved; no service method is ever called.
/// </summary>
[Trait("Category", "Mutation")]
public sealed class InfrastructureServiceRegistrationMutationTests
{
    public static TheoryData<Type, Type, ServiceLifetime> ExpectedTypeRegistrations => new()
    {
        { typeof(IProcessWrapper), typeof(ProcessWrapper), ServiceLifetime.Singleton },
        { typeof(IWmiQueryWrapper), typeof(WmiQueryWrapper), ServiceLifetime.Singleton },
        { typeof(IEnvironmentExitWrapper), typeof(EnvironmentExitWrapper), ServiceLifetime.Singleton },
        { typeof(IWinTrustWrapper), typeof(WinTrustWrapper), ServiceLifetime.Singleton },
        { typeof(IPrincipalContextWrapper), typeof(PrincipalContextWrapper), ServiceLifetime.Singleton },
        { typeof(ILsaSecretWrapper), typeof(LsaSecretWrapper), ServiceLifetime.Singleton },
        { typeof(IOutboundPortOsProcessControl), typeof(AdapterWindowsProcessControlWrapper), ServiceLifetime.Singleton },
        { typeof(IOutboundPortFileSystem), typeof(AdapterWindowsFileSystem), ServiceLifetime.Singleton },
        { typeof(IOutboundPortApplicationLifetime), typeof(AdapterWindowsApplicationLifetimeHandler), ServiceLifetime.Singleton },
        { typeof(AdapterWindowsBrowserExtensionDeploymentProvider), typeof(AdapterWindowsBrowserExtensionDeploymentProvider), ServiceLifetime.Singleton },
        { typeof(IOutboundPortUpdate), typeof(AdapterGitHubUpdateService), ServiceLifetime.Singleton },
        { typeof(IOutboundPortFileDeletion), typeof(AdapterWindowsFileDeletionService), ServiceLifetime.Singleton },
        { typeof(IOutboundPortEncryption), typeof(AdapterWindowsEncryptionUtility), ServiceLifetime.Singleton },
        { typeof(IOutboundPortExecutableSignatureVerifier), typeof(AdapterWindowsAuthenticodeVerifier), ServiceLifetime.Singleton },
        { typeof(IOutboundPortBrowserFactory), typeof(AdapterBrowserFactory), ServiceLifetime.Singleton },
        { typeof(IBrowserProcessService), typeof(WindowsBrowserProcessService), ServiceLifetime.Singleton },
        { typeof(IOutboundPortTabRestarterConfigRepository), typeof(AdapterTabRestarterConfigRepository), ServiceLifetime.Singleton },
        { typeof(IOutboundPortBrowserDiscoveryProvider), typeof(AdapterWindowsBrowserDiscoveryProvider), ServiceLifetime.Singleton },
        { typeof(IOutboundPortSystemInfoProvider), typeof(AdapterWindowsSystemInfoProvider), ServiceLifetime.Singleton },
        { typeof(IOutboundPortEVisitorApiProvider), typeof(AdapterEVisitorApiProvider), ServiceLifetime.Singleton },
        { typeof(IOutboundPortProcessInfoProvider), typeof(AdapterProcessInfoProvider), ServiceLifetime.Singleton },
        { typeof(IOutboundPortAppPathProvider), typeof(AdapterWindowsAppPathProvider), ServiceLifetime.Singleton },
        { typeof(IOutboundPortNetworkProvider), typeof(AdapterWindowsNetworkProvider), ServiceLifetime.Singleton },
        { typeof(IOutboundPortOsAppPathProvider), typeof(AdapterWindowsOsAppPathProvider), ServiceLifetime.Singleton },
        { typeof(AdapterWmiHardwareProvider), typeof(AdapterWmiHardwareProvider), ServiceLifetime.Singleton },
        { typeof(AdapterChromeBrowserWrapper), typeof(AdapterChromeBrowserWrapper), ServiceLifetime.Transient },
        { typeof(AdapterFirefoxBrowserWrapper), typeof(AdapterFirefoxBrowserWrapper), ServiceLifetime.Transient },
        { typeof(AdapterEdgeBrowserWrapper), typeof(AdapterEdgeBrowserWrapper), ServiceLifetime.Transient },
        { typeof(AdapterBraveBrowserWrapper), typeof(AdapterBraveBrowserWrapper), ServiceLifetime.Transient },
        { typeof(AdapterVivaldiBrowserWrapper), typeof(AdapterVivaldiBrowserWrapper), ServiceLifetime.Transient },
        { typeof(IRestClient), typeof(RestSharpClient), ServiceLifetime.Singleton },
        { typeof(IOutboundPortApiAuthenticationProvider), typeof(AdapterEVisitorApiAuthenticationProvider), ServiceLifetime.Singleton },
        { typeof(IOutboundPortActiveDirectoryProvider), typeof(AdapterWindowsActiveDirectoryProvider), ServiceLifetime.Singleton },
        { typeof(IOutboundPortCredentialValidationProvider), typeof(AdapterWindowsCredentialValidationProvider), ServiceLifetime.Singleton },
        { typeof(IOutboundPortAppVersionInfoProvider), typeof(AdapterWindowsAppVersionInfoProvider), ServiceLifetime.Singleton },
        { typeof(IOutboundPortSystemConfigurationRepository), typeof(AdapterWindowsRegistryRepository), ServiceLifetime.Singleton },
        { typeof(IOutboundPortAutoStartRepository), typeof(AdapterWindowsStartupRepository), ServiceLifetime.Singleton },
        { typeof(IOutboundPortBrowserConfigRepository), typeof(AdapterWindowsStartupRepository), ServiceLifetime.Singleton },
        { typeof(IOutboundPortOsAutoLogonRepository), typeof(AdapterWindowsAutoLogonRepository), ServiceLifetime.Singleton },
        { typeof(IWindowsLogonSettingsWrapper), typeof(WindowsLogonSettingsWrapper), ServiceLifetime.Singleton },
        { typeof(AdapterEVRestarterConfigRepository), typeof(AdapterEVRestarterConfigRepository), ServiceLifetime.Singleton },
        { typeof(IValidator<ConfigureAutoLogonRequest>), typeof(ConfigureAutoLogonValidator), ServiceLifetime.Singleton },
        { typeof(IValidator<DeleteBrowserContentRequest>), typeof(DeleteBrowserContentValidator), ServiceLifetime.Singleton },
        { typeof(IValidator<ManageRestarterCycleRequest>), typeof(ManageRestarterCycleValidator), ServiceLifetime.Singleton },
        { typeof(IOutboundPortApplicationValidator<>), typeof(AdapterFluentValidationWrapper<>), ServiceLifetime.Transient },
    };

    public static TheoryData<BrowserType, Type> ExpectedKeyedBrowsers => new()
    {
        { BrowserType.Chrome, typeof(AdapterChromeBrowserWrapper) },
        { BrowserType.Firefox, typeof(AdapterFirefoxBrowserWrapper) },
        { BrowserType.Edge, typeof(AdapterEdgeBrowserWrapper) },
        { BrowserType.Brave, typeof(AdapterBraveBrowserWrapper) },
        { BrowserType.Vivaldi, typeof(AdapterVivaldiBrowserWrapper) },
    };

    public static TheoryData<string> NamedHttpClients => new()
    {
        RestSharpClient.HttpClientName,
        AdapterHttpClientDownloadHandler.HttpClientName,
    };

    [Theory]
    [MemberData(nameof(ExpectedTypeRegistrations))]
    public void AddInfrastructureServices_ShouldRegisterTheImplementation(Type serviceType, Type implementationType, ServiceLifetime lifetime)
    {
        ServiceCollection services = new();

        services.AddInfrastructureServices();

        ServiceDescriptor descriptor = services.Where(candidate => candidate.ServiceType == serviceType && !candidate.IsKeyedService).ShouldHaveSingleItem();
        descriptor.ImplementationType.ShouldBe(implementationType);
        descriptor.Lifetime.ShouldBe(lifetime);
    }

    [Theory]
    [MemberData(nameof(ExpectedKeyedBrowsers))]
    public void AddInfrastructureServices_ShouldRegisterEveryBrowserUnderItsType(BrowserType browserType, Type implementationType)
    {
        ServiceCollection services = new();

        services.AddInfrastructureServices();

        ServiceDescriptor descriptor = services
            .Where(candidate => candidate.ServiceType == typeof(IOutboundPortBrowser) && candidate.IsKeyedService && Equals(candidate.ServiceKey, browserType))
            .ShouldHaveSingleItem();
        descriptor.KeyedImplementationType.ShouldBe(implementationType);
        descriptor.Lifetime.ShouldBe(ServiceLifetime.Transient);
    }

    [Fact]
    public void AddInfrastructureServices_ShouldRegisterTheSystemTimeProvider()
    {
        ServiceCollection services = new();

        services.AddInfrastructureServices();

        services.Last(candidate => candidate.ServiceType == typeof(TimeProvider)).ImplementationInstance.ShouldBeSameAs(TimeProvider.System);
    }

    [Fact]
    public void AddInfrastructureServices_ShouldReturnTheSameCollection()
    {
        ServiceCollection services = new();

        IServiceCollection result = services.AddInfrastructureServices();

        result.ShouldBeSameAs(services);
    }

    [Fact]
    public void AddInfrastructureServices_ShouldShareOneExtensionDeploymentProviderForBothPorts()
    {
        using ServiceProvider provider = BuildProvider();

        AdapterWindowsBrowserExtensionDeploymentProvider deploymentProvider = provider.GetRequiredService<AdapterWindowsBrowserExtensionDeploymentProvider>();

        provider.GetRequiredService<IOutboundPortBrowserExtensionDeployment>().ShouldBeSameAs(deploymentProvider);
        provider.GetRequiredService<IOutboundPortBrowserExtensionPathProvider>().ShouldBeSameAs(deploymentProvider);
    }

    [Fact]
    public void AddInfrastructureServices_ShouldShareOneWmiProviderForHardwareAndOsEdition()
    {
        using ServiceProvider provider = BuildProvider();

        AdapterWmiHardwareProvider wmiProvider = provider.GetRequiredService<AdapterWmiHardwareProvider>();

        provider.GetRequiredService<IOutboundPortHardwareInfoProvider>().ShouldBeSameAs(wmiProvider);
        provider.GetRequiredService<IOutboundPortOsEditionProvider>().ShouldBeSameAs(wmiProvider);
    }

    [Fact]
    public void AddInfrastructureServices_ShouldProvideTheHttpDownloadHandler()
    {
        using ServiceProvider provider = BuildProvider();

        provider.GetRequiredService<IOutboundPortHttpDownload>().ShouldBeOfType<AdapterHttpClientDownloadHandler>();
    }

    [Fact]
    public void AddInfrastructureServices_ShouldEncryptTheConfigurationRepository()
    {
        using ServiceProvider provider = BuildProvider();

        provider.GetRequiredService<IOutboundPortEVisitorConfigRepository>().ShouldBeOfType<AdapterEncryptedEVisitorConfigRepositoryDecorator>();
    }

    [Fact]
    public void AddInfrastructureServices_ShouldProvideAnAutomaticallyReplenishingTokenBucket()
    {
        using ServiceProvider provider = BuildProvider();

        TokenBucketRateLimiter rateLimiter = provider.GetRequiredService<RateLimiter>().ShouldBeOfType<TokenBucketRateLimiter>();

        rateLimiter.IsAutoReplenishing.ShouldBeTrue();
        rateLimiter.ReplenishmentPeriod.ShouldBe(TimeSpan.FromMinutes(1));
        rateLimiter.GetStatistics()!.CurrentAvailablePermits.ShouldBe(30);
    }

    [Fact]
    public void AddInfrastructureServices_ShouldLimitTheResponseBufferOfTheApiClient()
    {
        using ServiceProvider provider = BuildProvider();

        using HttpClient client = provider.GetRequiredService<IHttpClientFactory>().CreateClient(RestSharpClient.HttpClientName);

        client.MaxResponseContentBufferSize.ShouldBe(RestSharpClient.MaxAllowedResponseSizeBytes);
    }

    [Theory]
    [MemberData(nameof(NamedHttpClients))]
    public void AddInfrastructureServices_ShouldRecycleTheHandlersOfTheNamedClientsAfterFiveMinutes(string clientName)
    {
        using ServiceProvider provider = BuildProvider();

        HttpClientFactoryOptions options = provider.GetRequiredService<IOptionsMonitor<HttpClientFactoryOptions>>().Get(clientName);

        options.HandlerLifetime.ShouldBe(TimeSpan.FromMinutes(5));
    }

    private static ServiceProvider BuildProvider()
    {
        ServiceCollection services = new();
        services.AddLogging();
        services.AddInfrastructureServices();

        return services.BuildServiceProvider();
    }
}
