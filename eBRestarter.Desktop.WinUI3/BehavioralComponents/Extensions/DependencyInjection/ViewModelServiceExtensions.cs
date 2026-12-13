using Microsoft.Extensions.DependencyInjection;
using eBRestarter.Presentation.UIStateComponents.ViewModels.Components;
using eBRestarter.Presentation.UIStateComponents.ViewModels.Dialogs;
using eBRestarter.Presentation.UIStateComponents.ViewModels.Pages;

namespace eBRestarter.Desktop.WinUI3.BehavioralComponents.Extensions.DependencyInjection;

public static class ViewModelServiceExtensions
{
    public static IServiceCollection AddViewModels(this IServiceCollection services)
    {
        services.AddSingleton<EBRestarter>();
        services.AddSingleton<ViewModelRestartTask>();
        services.AddSingleton<ViewModelRestarterProperties>();
        services.AddSingleton<ViewModelGeneralOverview>();
        services.AddSingleton<ViewModelInstalledBrowsers>();
        services.AddSingleton<ViewModelOptionsGeneral>();
        services.AddSingleton<ViewModelOptionsApi>();
        services.AddSingleton<ViewModelOptionsExtension>();
        services.AddSingleton<ViewModelInfocenter>();
        services.AddSingleton<ViewModelUpdateCheck>();

        services.AddTransient<ViewModelAbout>();
        services.AddTransient<ViewModelDeleteBrowserContent>();
        services.AddTransient<ViewModelActivateApi>();
        services.AddTransient<ViewModelTurnOffEdgeStartupBoost>();

        return services;
    }
}
