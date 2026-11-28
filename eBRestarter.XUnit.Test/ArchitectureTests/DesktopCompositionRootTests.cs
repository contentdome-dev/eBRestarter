using Shouldly;

namespace eBRestarter.XUnit.Test.ArchitectureTests;

/// <summary>
/// Only the composition root of the desktop project (App and the DI registrations) may reference the infrastructure.
/// </summary>
[Trait("Category", "Architecture")]
public sealed class DesktopCompositionRootTests
{
    private const string InfrastructureNamespace = "eBRestarter.Infrastructure";

    private static readonly string[] CompositionRoot = ["App.xaml.cs", Path.Combine("BehavioralComponents", "Extensions", "DependencyInjection")];

    [Fact]
    public void DesktopCode_ShouldReferenceTheInfrastructureOnlyInTheCompositionRoot()
    {
        var violations = DesktopSources.RelativePaths()
            .Where(path => !CompositionRoot.Any(root => path.StartsWith(root, StringComparison.OrdinalIgnoreCase)))
            .Where(path => DesktopSources.Read(path).Contains(InfrastructureNamespace, StringComparison.Ordinal))
            .ToList();

        violations.ShouldBeEmpty("views and UI services talk to the application layer, not to adapters");
    }
}
