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
using eBRestarter.Infrastructure.AutoLogon.BehavioralComponents.Wrappers.Interfaces;
using eBRestarter.Infrastructure.Browsers.Adapters.Outbound;
using eBRestarter.Infrastructure.Browsers.Adapters.Outbound.Chromium;
using eBRestarter.Infrastructure.Browsers.Adapters.Outbound.Factory;
using eBRestarter.Infrastructure.Browsers.Adapters.Outbound.Gecko;
using eBRestarter.Infrastructure.Browsers.BehavioralComponents.Services;
using eBRestarter.Infrastructure.Cleanup.Adapters.Outbound;
using eBRestarter.Infrastructure.Cleanup.BehavioralComponents.Validators;
using eBRestarter.Infrastructure.Common.Adapters.Outbound;
using eBRestarter.Infrastructure.Platform.Adapters.Outbound;
using eBRestarter.Infrastructure.Platform.BehavioralComponents.Wrappers;
using eBRestarter.Infrastructure.Platform.BehavioralComponents.Wrappers.Interfaces;
using eBRestarter.Infrastructure.RestartCycle.BehavioralComponents.Validators;
using eBRestarter.Infrastructure.Settings.Adapters.Outbound;
using eBRestarter.Infrastructure.SystemInfo.Adapters.Outbound;
using eBRestarter.Infrastructure.Update.Adapters.Outbound;
using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace eBRestarter.Infrastructure.Common.BehavioralComponents.Extensions.DependencyInjection;

public static class InfrastructureServiceRegistration
{
    public static IServiceCollection AddInfrastructureServices(this IServiceCollection services)
    {
        services.AddSingleton<IProcessWrapper, ProcessWrapper>();
        services.AddSingleton<IWmiQueryWrapper, WmiQueryWrapper>();
        services.AddSingleton<IEnvironmentExitWrapper, EnvironmentExitWrapper>();
        services.AddSingleton<IWinTrustWrapper, WinTrustWrapper>();
        services.AddSingleton<IOutboundPortOsProcessControl, AdapterWindowsProcessControlWrapper>();
        services.AddSingleton<IOutboundPortFileSystem, AdapterWindowsFileSystem>();
        services.AddSingleton<IOutboundPortApplicationLifetime, AdapterWindowsApplicationLifetimeHandler>();
        services.AddSingleton<AdapterWindowsBrowserExtensionDeploymentProvider>();
        services.AddSingleton<IOutboundPortBrowserExtensionDeployment>(serviceProvider => serviceProvider.GetRequiredService<AdapterWindowsBrowserExtensionDeploymentProvider>());
        services.AddSingleton<IOutboundPortBrowserExtensionPathProvider>(serviceProvider => serviceProvider.GetRequiredService<AdapterWindowsBrowserExtensionDeploymentProvider>());
        services.AddSingleton<IOutboundPortUpdate, AdapterGitHubUpdateService>();
        services.AddSingleton<IOutboundPortFileDeletion, AdapterWindowsFileDeletionService>();
        services.AddSingleton<IOutboundPortEncryption, AdapterWindowsEncryptionUtility>();

        services.AddSingleton<IOutboundPortExecutableSignatureVerifier, AdapterWindowsAuthenticodeVerifier>();
        services.AddSingleton<IOutboundPortBrowserFactory, AdapterBrowserFactory>();
        services.AddSingleton<IBrowserProcessService, WindowsBrowserProcessService>();
        services.AddSingleton<IOutboundPortTabRestarterConfigRepository, AdapterTabRestarterConfigRepository>();
        services.AddSingleton<IOutboundPortBrowserDiscoveryProvider, AdapterWindowsBrowserDiscoveryProvider>();
        services.AddSingleton<IOutboundPortSystemInfoProvider, AdapterWindowsSystemInfoProvider>();
        services.AddSingleton<IOutboundPortEVisitorApiProvider, AdapterEVisitorApiProvider>();

        services.AddSingleton<IOutboundPortProcessInfoProvider, AdapterProcessInfoProvider>();
        services.AddSingleton<IOutboundPortAppPathProvider, AdapterWindowsAppPathProvider>();
        services.AddSingleton<IOutboundPortHardwareInfoProvider>(provider => provider.GetRequiredService<AdapterWmiHardwareProvider>());
        services.AddSingleton<IOutboundPortOsEditionProvider>(provider => provider.GetRequiredService<AdapterWmiHardwareProvider>());
        services.AddSingleton<IOutboundPortNetworkProvider, AdapterWindowsNetworkProvider>();

        services.AddSingleton<IOutboundPortOsAppPathProvider, AdapterWindowsOsAppPathProvider>();
        services.AddSingleton<AdapterWmiHardwareProvider>();

        services.AddTransient<AdapterChromeBrowserWrapper>();
        services.AddTransient<AdapterFirefoxBrowserWrapper>();
        services.AddTransient<AdapterEdgeBrowserWrapper>();
        services.AddTransient<AdapterBraveBrowserWrapper>();
        services.AddTransient<AdapterVivaldiBrowserWrapper>();

        services.AddKeyedTransient<IOutboundPortBrowser, AdapterChromeBrowserWrapper>(BrowserType.Chrome);
        services.AddKeyedTransient<IOutboundPortBrowser, AdapterFirefoxBrowserWrapper>(BrowserType.Firefox);
        services.AddKeyedTransient<IOutboundPortBrowser, AdapterEdgeBrowserWrapper>(BrowserType.Edge);
        services.AddKeyedTransient<IOutboundPortBrowser, AdapterBraveBrowserWrapper>(BrowserType.Brave);
        services.AddKeyedTransient<IOutboundPortBrowser, AdapterVivaldiBrowserWrapper>(BrowserType.Vivaldi);

        services.AddHttpClient(RestSharpClient.HttpClientName,
                client => client.MaxResponseContentBufferSize = RestSharpClient.MaxAllowedResponseSizeBytes)
                .SetHandlerLifetime(TimeSpan.FromMinutes(5))
                .AddStandardResilienceHandler();

        services.AddHttpClient(AdapterHttpClientDownloadHandler.HttpClientName)
                .SetHandlerLifetime(TimeSpan.FromMinutes(5));

        services.AddSingleton<System.Threading.RateLimiting.RateLimiter>(_ => new System.Threading.RateLimiting.TokenBucketRateLimiter(new System.Threading.RateLimiting.TokenBucketRateLimiterOptions
        {
            TokenLimit = 30,
            TokensPerPeriod = 30,
            ReplenishmentPeriod = TimeSpan.FromMinutes(1),
            QueueLimit = 100,
            QueueProcessingOrder = System.Threading.RateLimiting.QueueProcessingOrder.OldestFirst,
            AutoReplenishment = true
        }));

        services.AddSingleton<IOutboundPortHttpDownload>(static serviceProvider =>
            new AdapterHttpClientDownloadHandler(
                serviceProvider.GetRequiredService<System.Net.Http.IHttpClientFactory>(),
                serviceProvider.GetRequiredService<TimeProvider>()));

        services.AddSingleton<IRestClient, RestSharpClient>();
        services.AddSingleton<IOutboundPortApiAuthenticationProvider, AdapterEVisitorApiAuthenticationProvider>();
        services.AddSingleton<IPrincipalContextWrapper, PrincipalContextWrapper>();
        services.AddSingleton<IOutboundPortActiveDirectoryProvider, AdapterWindowsActiveDirectoryProvider>();
        services.AddSingleton<IOutboundPortCredentialValidationProvider, AdapterWindowsCredentialValidationProvider>();
        services.AddSingleton<IOutboundPortAppVersionInfoProvider, AdapterWindowsAppVersionInfoProvider>();

        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<IOutboundPortSystemConfigurationRepository, AdapterWindowsRegistryRepository>();
        services.AddSingleton<IOutboundPortAutoStartRepository, AdapterWindowsStartupRepository>();
        services.AddSingleton<IOutboundPortBrowserConfigRepository, AdapterWindowsStartupRepository>();
        services.AddSingleton<ILsaSecretWrapper, LsaSecretWrapper>();
        services.AddSingleton<IWindowsLogonSettingsWrapper, WindowsLogonSettingsWrapper>();
        services.AddSingleton<IOutboundPortOsAutoLogonRepository, AdapterWindowsAutoLogonRepository>();
        services.AddSingleton<AdapterEVRestarterConfigRepository>();

        services.AddSingleton<IOutboundPortEVisitorConfigRepository>(provider =>
            new AdapterEncryptedEVisitorConfigRepositoryDecorator(
                provider.GetRequiredService<AdapterEVRestarterConfigRepository>(),
                provider.GetRequiredService<IOutboundPortEncryption>(),
                provider.GetRequiredService<ILogger<AdapterEncryptedEVisitorConfigRepositoryDecorator>>()
            ));


        // Registered explicitly instead of scanning the assembly: the trimmer cannot see validators
        // that are only found through reflection and would remove them from the published app.
        services.AddSingleton<IValidator<ConfigureAutoLogonRequest>, ConfigureAutoLogonValidator>();
        services.AddSingleton<IValidator<DeleteBrowserContentRequest>, DeleteBrowserContentValidator>();
        services.AddSingleton<IValidator<ManageRestarterCycleRequest>, ManageRestarterCycleValidator>();
        services.AddTransient(typeof(IOutboundPortApplicationValidator<>), typeof(AdapterFluentValidationWrapper<>));

        return services;
    }
}
