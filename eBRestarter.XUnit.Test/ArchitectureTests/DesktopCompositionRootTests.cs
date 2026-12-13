using Shouldly;

namespace eBRestarter.XUnit.Test.ArchitectureTests;

/// <summary>
/// Only the composition root of the desktop project (App and the DI registrations) may reference the infrastructure
/// or outbound ports.
/// </summary>
[Trait("Category", "Architecture")]
public sealed class DesktopCompositionRootTests
{
    private const string InfrastructureNamespace = "eBRestarter.Infrastructure";
    private const string OutboundPortsNamespaceSegment = ".Ports.Outbound";

    private static readonly string[] CompositionRoot = ["App.xaml.cs", Path.Combine("BehavioralComponents", "Extensions", "DependencyInjection")];

    [Fact]
    public void DesktopCode_ShouldReferenceTheInfrastructureOnlyInTheCompositionRoot()
    {
        List<string> violations = SourcesOutsideTheCompositionRoot()
            .Where(path => DesktopSources.Read(path).Contains(InfrastructureNamespace, StringComparison.Ordinal))
            .ToList();

        violations.ShouldBeEmpty("views and UI services talk to the application layer, not to adapters");
    }

    [Fact]
    public void DesktopCode_ShouldUseOutboundPortsOnlyInTheCompositionRoot()
    {
        List<string> violations = SourcesOutsideTheCompositionRoot()
            .Where(path => DesktopSources.Read(path).Contains(OutboundPortsNamespaceSegment, StringComparison.Ordinal))
            .ToList();

        violations.ShouldBeEmpty("views and UI services reach outbound ports only through use cases and inbound ports");
    }

    private static IEnumerable<string> SourcesOutsideTheCompositionRoot()
    {
        return DesktopSources.RelativePaths()
            .Where(path => !CompositionRoot.Any(root => path.StartsWith(root, StringComparison.OrdinalIgnoreCase)));
    }
}
