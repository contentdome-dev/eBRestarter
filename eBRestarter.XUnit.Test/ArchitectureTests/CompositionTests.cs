using System.Reflection;
using CommunityToolkit.Mvvm.ComponentModel;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Shouldly;
using eBRestarter.Application.Browsers.ObjectArchetypes.Enums;
using eBRestarter.Application.Browsers.ObjectArchetypes.Models;
using eBRestarter.Infrastructure.Common.BehavioralComponents.Extensions.DependencyInjection;
using eBRestarter.Presentation.BehavioralComponents.Services.Interfaces;
using eBRestarter.Presentation.UIStateComponents.ViewModels.Components;

namespace eBRestarter.XUnit.Test.ArchitectureTests;

/// <summary>
/// Builds the real container of application and infrastructure, so a missing or broken registration fails
/// here instead of at the first start of the app.
/// </summary>
[Trait("Category", "Architecture")]
public sealed class CompositionTests
{
    private static ServiceCollection CreateServices()
    {
        ServiceCollection services = new();
        services.AddLogging();
        services.AddInfrastructureServices();
        services.AddApplicationServices();
        return services;
    }

    [Fact]
    public void ApplicationAndInfrastructure_ShouldBuildWithValidation()
    {
        using ServiceProvider provider = CreateServices().BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true });

        provider.ShouldNotBeNull();
    }

    [Fact]
    public void EveryViewModelDependency_ShouldBeRegisteredOrProvidedByTheUi()
    {
        ServiceCollection services = CreateServices();
        HashSet<Type> registered = services.Select(descriptor => descriptor.ServiceType).ToHashSet();

        List<Type> viewModels = typeof(ViewModelRestartTask).Assembly.GetTypes()
            .Where(type => type is { IsClass: true, IsAbstract: false } && typeof(ObservableObject).IsAssignableFrom(type) && type.Name.StartsWith("ViewModel", StringComparison.Ordinal))
            .ToList();

        viewModels.ShouldNotBeEmpty();

        HashSet<string> missing = [];
        foreach (Type viewModel in viewModels)
        {
            foreach (ConstructorInfo constructor in viewModel.GetConstructors())
            {
                foreach (ParameterInfo parameter in constructor.GetParameters())
                {
                    if (!IsSatisfied(parameter.ParameterType, registered))
                    {
                        missing.Add($"{viewModel.Name}: {parameter.ParameterType.Name}");
                    }
                }
            }
        }

        missing.ShouldBeEmpty();
    }

    private static bool IsSatisfied(Type parameter, HashSet<Type> registered)
    {
        if (registered.Contains(parameter) || (parameter.IsGenericType && registered.Contains(parameter.GetGenericTypeDefinition())))
        {
            return true;
        }

        // UI service contracts of the presentation layer are implemented by the WinUI project.
        if (parameter.IsInterface && parameter.Assembly == typeof(IDialogService).Assembly)
        {
            return true;
        }

        // Logging comes from the host; browser data is passed in by the parent ViewModel.
        return parameter == typeof(ILoggerFactory)
            || (parameter.IsGenericType && parameter.GetGenericTypeDefinition() == typeof(ILogger<>))
            || parameter == typeof(BrowserInfo)
            || parameter == typeof(BrowserType);
    }
}
