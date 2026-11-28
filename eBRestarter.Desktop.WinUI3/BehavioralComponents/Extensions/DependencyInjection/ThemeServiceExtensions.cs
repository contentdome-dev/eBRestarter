using Microsoft.Extensions.DependencyInjection;
using eBRestarter.Desktop.WinUI3.BehavioralComponents.Handlers;
using eBRestarter.Presentation.BehavioralComponents.Handlers.Interfaces;

namespace eBRestarter.Desktop.WinUI3.BehavioralComponents.Extensions.DependencyInjection;

public static class ThemeServiceExtensions
{
    public static IServiceCollection AddThemeHandler(this IServiceCollection services)
    {
        services.AddSingleton<IThemeHandler, ThemeHandler>();

        return services;
    }
}
