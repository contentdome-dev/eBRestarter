using Microsoft.Extensions.DependencyInjection;
using eBRestarter.Desktop.WinUI3.BehavioralComponents.Services;
using eBRestarter.Presentation.BehavioralComponents.Services;
using eBRestarter.Presentation.BehavioralComponents.Services.Interfaces;

namespace eBRestarter.Desktop.WinUI3.BehavioralComponents.Extensions.DependencyInjection;

public static class DialogServiceExtensions
{
    public static IServiceCollection AddDialogServiceExtensions(this IServiceCollection services)
    {
        services.AddSingleton<IDialogQueue, DialogQueueService>();
        services.AddSingleton<IDialogService, DialogService>();

        return services;
    }
}

