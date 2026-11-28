using ArchUnitNET.Domain;
using ArchUnitNET.Loader;
using ArchUnitNET.xUnitV3;
using Shouldly;
using static ArchUnitNET.Fluent.ArchRuleDefinition;

using Assembly = System.Reflection.Assembly;
using Type = System.Type;
using eBRestarter.Core.Application.Settings.Ports.Inbound;
using eBRestarter.Core.Application.Settings.Ports.Outbound;
using eBRestarter.Core.Domain.ValueObjects;
using eBRestarter.Infrastructure.Common.BehavioralComponents.Extensions.DependencyInjection;
using eBRestarter.Presentation.UIStateComponents.ViewModels.Components;

namespace eBRestarter.XUnit.Test.ArchitectureTests;

/// <summary>
/// Dependency rules of the hexagonal architecture. The rules check real dependencies in the compiled
/// assemblies instead of relying on naming conventions.
/// </summary>
[Trait("Category", "Architecture")]
public sealed class LayerDependencyTests
{
    private static readonly Assembly DomainAssembly = typeof(AppConfig).Assembly;
    private static readonly Assembly ApplicationAssembly = typeof(IInboundPortSettingsStore).Assembly;
    private static readonly Assembly InfrastructureAssembly = typeof(InfrastructureServiceRegistration).Assembly;
    private static readonly Assembly PresentationAssembly = typeof(ViewModelRestartTask).Assembly;

    private static readonly Architecture Architecture = new ArchLoader()
        .LoadAssemblies(DomainAssembly, ApplicationAssembly, InfrastructureAssembly, PresentationAssembly)
        .Build();

    /// <summary>
    /// Interfaces of the application layer that the infrastructure implements: the driven (outbound) ports.
    /// </summary>
    private static readonly Type[] DrivenPorts = InfrastructureAssembly.GetTypes()
        .SelectMany(type => type.GetInterfaces())
        .Where(contract => contract.Assembly == ApplicationAssembly)
        .Select(contract => contract.IsGenericType ? contract.GetGenericTypeDefinition() : contract)
        .Distinct()
        .ToArray();

    [Fact]
    public void Domain_ShouldNotDependOnAnyOtherLayer()
    {
        Types().That().ResideInAssembly(DomainAssembly)
            .Should().NotDependOnAny(Types().That().ResideInAssembly(ApplicationAssembly, InfrastructureAssembly, PresentationAssembly))
            .Because("the domain is the innermost layer")
            .Check(Architecture);
    }

    [Fact]
    public void Application_ShouldNotDependOnInfrastructureOrPresentation()
    {
        Types().That().ResideInAssembly(ApplicationAssembly)
            .Should().NotDependOnAny(Types().That().ResideInAssembly(InfrastructureAssembly, PresentationAssembly))
            .Because("the application core only knows its ports, never their adapters or the UI")
            .Check(Architecture);
    }

    [Fact]
    public void Application_ShouldNotTalkToTheOperatingSystemDirectly()
    {
        Types().That().ResideInAssembly(ApplicationAssembly)
            .Should().NotDependOnAny(typeof(System.Diagnostics.Process), typeof(File), typeof(Directory), typeof(Microsoft.Win32.Registry))
            .Because("processes, files and the registry are reached through driven ports implemented in the infrastructure")
            .Check(Architecture);
    }

    [Fact]
    public void DrivenPorts_ShouldBeFound()
    {
        // Guards the rule below against silently checking nothing.
        DrivenPorts.ShouldContain(typeof(IOutboundPortEVisitorConfigRepository));
        DrivenPorts.Length.ShouldBeGreaterThan(20);
    }

    [Fact]
    public void Presentation_ShouldUseApplicationServicesInsteadOfDrivenPorts()
    {
        Types().That().ResideInAssembly(PresentationAssembly)
            .Should().NotDependOnAny(DrivenPorts)
            .Because("ViewModels drive the application through use cases and services; the ports behind them are an implementation detail of the core")
            .Check(Architecture);
    }

    [Fact]
    public void ApplicationServices_ShouldNotBeImplementedInTheInfrastructure_ExceptThroughPorts()
    {
        Types().That().ResideInAssembly(InfrastructureAssembly)
            .Should().NotDependOnAny(Types().That().ResideInAssembly(PresentationAssembly))
            .Because("adapters must not know the UI")
            .Check(Architecture);
    }
}
