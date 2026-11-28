using Microsoft.Extensions.DependencyInjection;
using eBRestarter.Desktop.WinUI3.BehavioralComponents.Services;
using eBRestarter.Desktop.WinUI3.BehavioralComponents.Services.Interfaces;
using eBRestarter.Desktop.WinUI3.VisualUIComponents.Pages;
using eBRestarter.Presentation.BehavioralComponents.Services.Interfaces;

namespace eBRestarter.Desktop.WinUI3.BehavioralComponents.Extensions.DependencyInjection;

public static class NavigationServiceExtensions
{
    public static IServiceCollection AddNavigationService(this IServiceCollection services)
    {
        services.AddSingleton<INavigationHost>(_ =>
        {
            var navService = new NavigationService();
            navService.RegisterRoute("CommonOverview", typeof(P_CommonOverview));
            navService.RegisterRoute("RestarterProperties", typeof(P_RestarterProperties));
            navService.RegisterRoute("Options", typeof(P_Options));
            navService.RegisterRoute("Infocenter", typeof(P_Infocenter));
            navService.RegisterRoute("Settings", typeof(P_Settings));
            return navService;
        });
        services.AddSingleton<INavigationService>(provider => provider.GetRequiredService<INavigationHost>());

        return services;
    }
}
