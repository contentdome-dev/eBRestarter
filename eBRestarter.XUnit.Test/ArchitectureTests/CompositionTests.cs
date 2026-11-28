using System.Reflection;
using CommunityToolkit.Mvvm.ComponentModel;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Shouldly;
using eBRestarter.Core.Application.Browsers.ObjectArchetypes.Enums;
using eBRestarter.Core.Application.Browsers.ObjectArchetypes.Models;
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
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddInfrastructureServices();
        services.AddApplicationServices();
        return services;
    }

    [Fact]
    public void ApplicationAndInfrastructure_ShouldBuildWithValidation()
    {
        using var provider = CreateServices().BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true });

        provider.ShouldNotBeNull();
    }

    [Fact]
    public void EveryViewModelDependency_ShouldBeRegisteredOrProvidedByTheUi()
    {
        var services = CreateServices();
        var registered = services.Select(descriptor => descriptor.ServiceType).ToHashSet();

        var viewModels = typeof(ViewModelRestartTask).Assembly.GetTypes()
            .Where(type => type is { IsClass: true, IsAbstract: false } && typeof(ObservableObject).IsAssignableFrom(type) && type.Name.StartsWith("ViewModel", StringComparison.Ordinal))
            .ToList();

        viewModels.ShouldNotBeEmpty();

        var missing = viewModels
            .SelectMany(viewModel => viewModel.GetConstructors().SelectMany(constructor => constructor.GetParameters())
                .Select(parameter => (ViewModel: viewModel.Name, Parameter: parameter.ParameterType)))
            .Where(dependency => !IsSatisfied(dependency.Parameter, registered))
            .Select(dependency => $"{dependency.ViewModel}: {dependency.Parameter.Name}")
            .Distinct()
            .ToList();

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
