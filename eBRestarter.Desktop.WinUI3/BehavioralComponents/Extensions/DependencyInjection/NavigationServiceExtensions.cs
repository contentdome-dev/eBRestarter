using System;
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
        ArgumentNullException.ThrowIfNull(services);

        NavigationService navigationService = CreateNavigationService();

        services.AddSingleton<INavigationHost>(navigationService);
        services.AddSingleton<INavigationService>(navigationService);

        return services;
    }

    private static NavigationService CreateNavigationService()
    {
        NavigationService navigationService = new();
        navigationService.RegisterRoute("CommonOverview", typeof(P_CommonOverview));
        navigationService.RegisterRoute("RestarterProperties", typeof(P_RestarterProperties));
        navigationService.RegisterRoute("Options", typeof(P_Options));
        navigationService.RegisterRoute("Infocenter", typeof(P_Infocenter));
        navigationService.RegisterRoute("Settings", typeof(P_Settings));

        return navigationService;
    }
}
