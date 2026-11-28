using Shouldly;

namespace eBRestarter.XUnit.Test.ArchitectureTests;

/// <summary>
/// The WinUI project cannot be loaded into the test process, so this rule checks its sources: only the
/// composition root (App and the DI registrations) may reference the infrastructure.
/// </summary>
[Trait("Category", "Architecture")]
public sealed class DesktopCompositionRootTests
{
    private const string InfrastructureNamespace = "eBRestarter.Infrastructure";

    private static readonly string[] CompositionRoot = ["App.xaml.cs", Path.Combine("BehavioralComponents", "Extensions", "DependencyInjection")];

    [Fact]
    public void DesktopCode_ShouldReferenceTheInfrastructureOnlyInTheCompositionRoot()
    {
        string desktopDirectory = Path.Combine(FindRepositoryRoot(), "eBRestarter.Desktop.WinUI3");

        var violations = Directory.EnumerateFiles(desktopDirectory, "*.cs", SearchOption.AllDirectories)
            .Select(path => Path.GetRelativePath(desktopDirectory, path))
            .Where(path => !path.StartsWith("obj", StringComparison.OrdinalIgnoreCase) && !path.StartsWith("bin", StringComparison.OrdinalIgnoreCase))
            .Where(path => !CompositionRoot.Any(root => path.StartsWith(root, StringComparison.OrdinalIgnoreCase)))
            .Where(path => File.ReadAllText(Path.Combine(desktopDirectory, path)).Contains(InfrastructureNamespace, StringComparison.Ordinal))
            .ToList();

        violations.ShouldBeEmpty("views and UI services talk to the application layer, not to adapters");
    }

    private static string FindRepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);

        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "eBRestarter.sln")))
        {
            directory = directory.Parent;
        }

        return directory?.FullName ?? throw new DirectoryNotFoundException("Repository root (eBRestarter.sln) not found.");
    }
}
