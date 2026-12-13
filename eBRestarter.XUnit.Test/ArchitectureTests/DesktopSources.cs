namespace eBRestarter.XUnit.Test.ArchitectureTests;

/// <summary>
/// The WinUI project cannot be loaded into the test process, so the architecture rules for it read its sources.
/// </summary>
internal static class DesktopSources
{
    public static string RepositoryRoot { get; } = FindRepositoryRoot();

    public static string ProjectDirectory { get; } = Path.Combine(RepositoryRoot, "eBRestarter.Desktop.WinUI3");

    /// <summary>
    /// Returns the C# sources of the desktop project, relative to <see cref="ProjectDirectory"/> and without build output.
    /// </summary>
    public static IEnumerable<string> RelativePaths()
    {
        return Directory
            .EnumerateFiles(ProjectDirectory, "*.cs", SearchOption.AllDirectories)
            .Select(path => Path.GetRelativePath(ProjectDirectory, path))
            .Where(path => !path.StartsWith("obj", StringComparison.OrdinalIgnoreCase) && !path.StartsWith("bin", StringComparison.OrdinalIgnoreCase));
    }

    public static string Read(string relativePath) => File.ReadAllText(Path.Combine(ProjectDirectory, relativePath));

    private static string FindRepositoryRoot()
    {
        DirectoryInfo? directory = new(AppContext.BaseDirectory);

        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "eBRestarter.sln")))
        {
            directory = directory.Parent;
        }

        return directory?.FullName ?? throw new DirectoryNotFoundException("Repository root (eBRestarter.sln) not found.");
    }
}
