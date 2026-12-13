using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using ArchUnitNET.Domain;
using ArchUnitNET.Loader;
using ArchUnitNET.xUnitV3;
using CommunityToolkit.Mvvm.ComponentModel;
using Shouldly;
using static ArchUnitNET.Fluent.ArchRuleDefinition;

using eBRestarter.Application.Settings.Ports.Inbound;
using eBRestarter.Infrastructure.Common.BehavioralComponents.Extensions.DependencyInjection;
using eBRestarter.Presentation.UIStateComponents.ViewModels.Components;

using Assembly = System.Reflection.Assembly;
using Type = System.Type;
using eBRestarter.Domain.ValueObjects;

namespace eBRestarter.XUnit.Test.ArchitectureTests;

/// <summary>
/// The project combines feature slices with a classification vocabulary (UseCases, Ports, BehavioralComponents,
/// ObjectArchetypes, Adapters), classification prefixes (IInboundPort, IOutboundPort, Adapter, ViewModel) and
/// kind suffixes for behavioral components (Service, Handler, Provider, Helper, Wrapper).
/// These rules make sure that folder, name and actual role of a type always agree.
/// </summary>
[Trait("Category", "Architecture")]
public sealed partial class ClassificationRuleTests
{
    private const string InboundPortPrefix = "IInboundPort";
    private const string OutboundPortPrefix = "IOutboundPort";
    private const string AdapterPrefix = "Adapter";
    private const string ViewModelPrefix = "ViewModel";

    private static readonly Assembly DomainAssembly = typeof(AppConfig).Assembly;
    private static readonly Assembly ApplicationAssembly = typeof(IInboundPortSettingsStore).Assembly;
    private static readonly Assembly InfrastructureAssembly = typeof(InfrastructureServiceRegistration).Assembly;
    private static readonly Assembly PresentationAssembly = typeof(ViewModelRestartTask).Assembly;

    private static readonly Architecture Architecture = new ArchLoader()
        .LoadAssemblies(DomainAssembly, ApplicationAssembly, InfrastructureAssembly, PresentationAssembly)
        .Build();

    private static IEnumerable<Type> OwnTypes(Assembly assembly)
    {
        return assembly.GetTypes()
            .Where(type => !type.IsNested && type.Namespace is not null && !type.IsDefined(typeof(CompilerGeneratedAttribute)));
    }

    private static IEnumerable<Type> ImplementedApplicationInterfaces(Type type)
    {
        return type.GetInterfaces()
            .Where(contract => contract.Assembly == ApplicationAssembly)
            .Select(contract => contract.IsGenericType ? contract.GetGenericTypeDefinition() : contract);
    }

    private static string BaseName(Type type)
    {
        if (!type.IsGenericType)
        {
            return type.Name;
        }

        int genericArityIndex = type.Name.IndexOf('`', StringComparison.Ordinal);
        return type.Name[..genericArityIndex];
    }

    [Fact]
    public void ApplicationTypes_ShouldLiveInAFeatureSliceAndAClassification()
    {
        List<string?> misplaced = OwnTypes(ApplicationAssembly)
            .Where(type => !ApplicationNamespace().IsMatch(type.Namespace!))
            .Select(type => type.FullName)
            .ToList();

        misplaced.ShouldBeEmpty("application types belong to eBRestarter.Application.<Feature>.<UseCases|Ports.Inbound|Ports.Outbound|BehavioralComponents.*|ObjectArchetypes.*|Attributes>");
    }

    [Fact]
    public void OutboundPorts_ShouldBeTheInterfacesTheInfrastructureImplements()
    {
        List<Type> implementedByInfrastructure = OwnTypes(InfrastructureAssembly)
            .SelectMany(ImplementedApplicationInterfaces)
            .Distinct()
            .ToList();

        List<Type> declaredOutbound = OwnTypes(ApplicationAssembly)
            .Where(type => type.IsInterface && type.Name.StartsWith(OutboundPortPrefix, StringComparison.Ordinal))
            .ToList();

        implementedByInfrastructure.Where(port => !port.Name.StartsWith(OutboundPortPrefix, StringComparison.Ordinal))
            .Select(port => port.Name)
            .ShouldBeEmpty("interfaces implemented by an adapter are outbound ports and carry the IOutboundPort prefix");

        declaredOutbound.Where(port => !port.Namespace!.EndsWith(".Ports.Outbound", StringComparison.Ordinal))
            .Select(port => port.FullName)
            .ShouldBeEmpty("outbound ports live in <Feature>.Ports.Outbound");

        declaredOutbound.Except(implementedByInfrastructure)
            .Select(port => port.Name)
            .ShouldBeEmpty("every outbound port needs an adapter in the infrastructure");
    }

    [Fact]
    public void InboundPorts_ShouldBeImplementedByTheApplicationItself()
    {
        HashSet<Type> applicationImplementations = OwnTypes(ApplicationAssembly)
            .Where(type => type.IsClass)
            .SelectMany(ImplementedApplicationInterfaces)
            .ToHashSet();

        List<Type> inboundPorts = OwnTypes(ApplicationAssembly)
            .Where(type => type.IsInterface && type.Name.StartsWith(InboundPortPrefix, StringComparison.Ordinal))
            .ToList();

        inboundPorts.ShouldNotBeEmpty();
        inboundPorts.Where(port => !port.Namespace!.EndsWith(".Ports.Inbound", StringComparison.Ordinal))
            .Select(port => port.FullName)
            .ShouldBeEmpty("inbound ports live in <Feature>.Ports.Inbound");
        inboundPorts.Where(port => !applicationImplementations.Contains(port))
            .Select(port => port.Name)
            .ShouldBeEmpty("an inbound port is the entry point the application itself provides");
    }

    [Fact]
    public void PortFolders_ShouldOnlyContainPortInterfaces()
    {
        List<string?> wrong = OwnTypes(ApplicationAssembly)
            .Where(type => type.Namespace!.Contains(".Ports.", StringComparison.Ordinal))
            .Where(type => !type.IsInterface
                || (type.Namespace!.EndsWith(".Inbound", StringComparison.Ordinal) && !type.Name.StartsWith(InboundPortPrefix, StringComparison.Ordinal))
                || (type.Namespace!.EndsWith(".Outbound", StringComparison.Ordinal) && !type.Name.StartsWith(OutboundPortPrefix, StringComparison.Ordinal)))
            .Select(type => type.FullName)
            .ToList();

        wrong.ShouldBeEmpty();
    }

    [Fact]
    public void Adapters_ShouldImplementAnOutboundPort_AndBeNamedAndPlacedAccordingly()
    {
        List<Type> infrastructureClasses = OwnTypes(InfrastructureAssembly).Where(type => type.IsClass).ToList();

        List<Type> adapters = infrastructureClasses
            .Where(type => ImplementedApplicationInterfaces(type).Any(port => port.Name.StartsWith(OutboundPortPrefix, StringComparison.Ordinal)))
            .ToList();

        adapters.ShouldNotBeEmpty();
        adapters.Where(type => !type.Name.StartsWith(AdapterPrefix, StringComparison.Ordinal) || !type.Namespace!.EndsWith(".Adapters.Outbound", StringComparison.Ordinal))
            .Select(type => type.FullName)
            .ShouldBeEmpty("classes implementing an outbound port are named Adapter* and live in <Feature>.Adapters.Outbound");

        infrastructureClasses.Where(type => type.Namespace!.EndsWith(".Adapters.Outbound", StringComparison.Ordinal) && !adapters.Contains(type))
            .Select(type => type.FullName)
            .ShouldBeEmpty("Adapters.Outbound only contains adapters");
    }

    [Fact]
    public void UseCases_ShouldBeNamedAndPlacedAsUseCases()
    {
        List<string?> wrong = OwnTypes(ApplicationAssembly)
            .Where(type => type.Name.EndsWith("UseCase", StringComparison.Ordinal) != type.Namespace!.EndsWith(".UseCases", StringComparison.Ordinal))
            .Select(type => type.FullName)
            .ToList();

        wrong.ShouldBeEmpty("classes named *UseCase live in <Feature>.UseCases and nothing else does");
    }

    [Fact]
    public void BehavioralComponents_ShouldBeNamedAfterTheirKind()
    {
        Assembly[] assemblies = [ApplicationAssembly, InfrastructureAssembly, PresentationAssembly];
        int classifiedCount = 0;
        List<string?> wronglyNamed = [];

        foreach (Assembly assembly in assemblies)
        {
            foreach (Type type in OwnTypes(assembly))
            {
                if (!type.IsClass)
                {
                    continue;
                }

                Match kindMatch = BehaviorKind().Match(type.Namespace!);
                if (!kindMatch.Success)
                {
                    continue;
                }

                classifiedCount++;
                string expectedSuffix = kindMatch.Groups["kind"].Value;
                if (!BaseName(type).EndsWith(expectedSuffix, StringComparison.Ordinal))
                {
                    wronglyNamed.Add(type.FullName);
                }
            }
        }

        classifiedCount.ShouldBeGreaterThan(0);
        wronglyNamed.ShouldBeEmpty("classes in BehavioralComponents.Services, .Handlers, .Providers, .Helpers and .Wrappers end with Service, Handler, Provider, Helper or Wrapper; interfaces are named after the capability they offer");
    }

    [Fact]
    public void DesktopBehavioralComponents_ShouldBeNamedAfterTheirKind()
    {
        int classifiedCount = 0;
        List<string> wronglyNamed = [];

        foreach (string relativePath in DesktopSources.RelativePaths())
        {
            string source = DesktopSources.Read(relativePath);
            string namespaceName = FileNamespace().Match(source).Groups["name"].Value;
            Match kindMatch = BehaviorKind().Match(namespaceName);

            if (!kindMatch.Success)
            {
                continue;
            }

            string expectedSuffix = kindMatch.Groups["kind"].Value;
            foreach (Match declaration in TopLevelClass().Matches(source))
            {
                classifiedCount++;
                string className = declaration.Groups["name"].Value;
                if (!className.EndsWith(expectedSuffix, StringComparison.Ordinal))
                {
                    wronglyNamed.Add($"{namespaceName}.{className}");
                }
            }
        }

        classifiedCount.ShouldBeGreaterThan(0);
        wronglyNamed.ShouldBeEmpty("the same naming rule applies to the desktop project, checked on its sources");
    }

    [Fact]
    public void ObjectArchetypes_ShouldNotDependOnBehavior()
    {
        Type[] archetypes = new[] { ApplicationAssembly, InfrastructureAssembly, PresentationAssembly }
            .SelectMany(OwnTypes)
            .Where(type => type.Namespace!.Contains(".ObjectArchetypes", StringComparison.Ordinal))
            .ToArray();

        Type[] behavior = new[] { ApplicationAssembly, InfrastructureAssembly, PresentationAssembly }
            .SelectMany(OwnTypes)
            .Where(type => BehaviorNamespace().IsMatch(type.Namespace!))
            .ToArray();

        archetypes.ShouldNotBeEmpty();

        Types().That().Are(archetypes)
            .Should().NotDependOnAny(behavior)
            .Because("object archetypes are data: they must not call use cases, ports, services or adapters")
            .Check(Architecture);
    }

    [Fact]
    public void DomainValueObjects_ShouldBeImmutable()
    {
        List<string> mutable = [];

        foreach (Type type in OwnTypes(DomainAssembly))
        {
            if (!type.Namespace!.EndsWith(".ValueObjects", StringComparison.Ordinal))
            {
                continue;
            }

            foreach (PropertyInfo property in type.GetProperties(BindingFlags.Instance | BindingFlags.Public))
            {
                if (property.SetMethod is { IsPublic: true } setter
                    && !setter.ReturnParameter.GetRequiredCustomModifiers().Contains(typeof(IsExternalInit)))
                {
                    mutable.Add($"{type.Name}.{property.Name}");
                }
            }
        }

        mutable.ShouldBeEmpty("value objects change through 'with' expressions, not through setters");
    }

    [Fact]
    public void ViewModels_ShouldBeNamedAndPlacedAsViewModels()
    {
        List<Type> types = OwnTypes(PresentationAssembly).Where(type => type.IsClass).ToList();

        types.Where(type => type.Name.StartsWith(ViewModelPrefix, StringComparison.Ordinal)
                != type.Namespace!.Contains(".UIStateComponents.ViewModels", StringComparison.Ordinal))
            .Select(type => type.FullName)
            .ShouldBeEmpty("ViewModels are named ViewModel* and live in UIStateComponents.ViewModels (observable display models are ObjectArchetypes)");

        types.Where(type => type.Name.StartsWith(ViewModelPrefix, StringComparison.Ordinal) && !typeof(ObservableObject).IsAssignableFrom(type))
            .Select(type => type.FullName)
            .ShouldBeEmpty("ViewModels derive from ObservableObject");
    }

    [Fact]
    public void Interfaces_ShouldCarryAPortPrefix_OnlyInTheApplicationLayer()
    {
        List<string?> prefixedOutside = new[] { DomainAssembly, InfrastructureAssembly, PresentationAssembly }
            .SelectMany(OwnTypes)
            .Where(type => type.IsInterface && (BaseName(type).StartsWith(InboundPortPrefix, StringComparison.Ordinal) || BaseName(type).StartsWith(OutboundPortPrefix, StringComparison.Ordinal)))
            .Select(type => type.FullName)
            .ToList();

        prefixedOutside.ShouldBeEmpty("ports are part of the application core");
    }

    [GeneratedRegex(@"^eBRestarter\.Application\.[A-Za-z]+\.(UseCases|Ports\.(Inbound|Outbound)|BehavioralComponents(\.[A-Za-z]+)+|ObjectArchetypes(\.[A-Za-z]+)+|Attributes)$")]
    private static partial Regex ApplicationNamespace();

    [GeneratedRegex(@"\.(UseCases|Ports|BehavioralComponents|Adapters|UIStateComponents)(\.|$)")]
    private static partial Regex BehaviorNamespace();

    [GeneratedRegex(@"\.BehavioralComponents\.(?<kind>Service|Handler|Provider|Helper|Wrapper)s(\.|$)")]
    private static partial Regex BehaviorKind();

    [GeneratedRegex(@"^namespace\s+(?<name>[\w.]+)\s*;", RegexOptions.Multiline)]
    private static partial Regex FileNamespace();

    [GeneratedRegex(@"^(?:(?:public|internal|file|sealed|static|abstract|partial)\s+)*(?:class|record)\s+(?<name>\w+)", RegexOptions.Multiline)]
    private static partial Regex TopLevelClass();
}
