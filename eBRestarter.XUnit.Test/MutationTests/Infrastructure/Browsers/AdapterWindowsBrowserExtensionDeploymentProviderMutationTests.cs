using NSubstitute;
using Shouldly;
using eBRestarter.Core.Application.Platform.Ports.Outbound;
using eBRestarter.Infrastructure.Browsers.Adapters.Outbound;

namespace eBRestarter.XUnit.Test.MutationTests.Infrastructure.Browsers;

/// <summary>
/// Every path lies in a unique temporary folder: the application data folder is a substitute, and the app folder is
/// seven levels deep in the temporary folder, so even the solution folder six levels above it stays inside.
/// </summary>
[Trait("Category", "Mutation")]
public sealed class AdapterWindowsBrowserExtensionDeploymentProviderMutationTests : IDisposable
{
    private const string ManifestContent = """{ "name": "TabRestarter" }""";

    private readonly string _appData;
    private readonly string _applicationBaseDirectory;
    private readonly IOutboundPortAppPathProvider _pathProvider = Substitute.For<IOutboundPortAppPathProvider>();
    private readonly string _root = Path.Combine(Path.GetTempPath(), $"eB_Mutation_Extension_{Guid.NewGuid():N}");
    private readonly string _solution;
    private readonly string _source;
    private readonly string _target;

    public AdapterWindowsBrowserExtensionDeploymentProviderMutationTests()
    {
        _appData = Path.Combine(_root, "AppData");
        _solution = Path.Combine(_root, "Solution");
        _applicationBaseDirectory = Path.Combine(_solution, "eBRestarter.Desktop.WinUI3", "bin", "x64", "Release", "net11.0-windows", "win-x64") + Path.DirectorySeparatorChar;
        _source = Path.Combine(_applicationBaseDirectory, "TabRestarterExtension");
        _target = Path.Combine(_appData, "TabRestarterExtension");

        Directory.CreateDirectory(_appData);
        Directory.CreateDirectory(_applicationBaseDirectory);
        _pathProvider.RetrieveAppDataDirectory().Returns(_appData);
    }

    public void Dispose()
    {
        if (Directory.Exists(_root))
        {
            Directory.Delete(_root, recursive: true);
        }
    }

    [Fact]
    public void RetrieveExtensionFolderPath_ShouldPointIntoTheApplicationDataFolder_WhenTheExtensionIsDeployed()
    {
        CreateSut(loadsFromExtensionProject: false).RetrieveExtensionFolderPath().ShouldBe(_target);
    }

    [Fact]
    public void RetrieveExtensionFolderPath_ShouldPointToTheExtensionProjectOfTheSolution_WhenTheExtensionIsLoadedFromThere()
    {
        CreateSut(loadsFromExtensionProject: true).RetrieveExtensionFolderPath()
            .ShouldBe(Path.Combine(_solution, "eBRestarter.TabRestarterExtension", "TabRestarterExtension"));
    }

    [Fact]
    public void EnsureExtensionIsDeployed_ShouldCopyEveryFileAndFolder_WhenTheExtensionIsNotDeployedYet()
    {
        CreateSourceFile("manifest.json", ManifestContent);
        CreateSourceFile(Path.Combine("icons", "icon-128.png"), "png");
        Directory.CreateDirectory(Path.Combine(_source, "locales", "de"));

        CreateSut(loadsFromExtensionProject: false).EnsureExtensionIsDeployed();

        File.ReadAllText(Path.Combine(_target, "manifest.json")).ShouldBe(ManifestContent);
        File.ReadAllText(Path.Combine(_target, "icons", "icon-128.png")).ShouldBe("png");
        Directory.Exists(Path.Combine(_target, "locales", "de")).ShouldBeTrue();
    }

    [Fact]
    public void EnsureExtensionIsDeployed_ShouldCreateTheExtensionFolder_WhenTheExtensionIsEmpty()
    {
        Directory.CreateDirectory(_source);

        CreateSut(loadsFromExtensionProject: false).EnsureExtensionIsDeployed();

        Directory.Exists(_target).ShouldBeTrue();
    }

    [Fact]
    public void EnsureExtensionIsDeployed_ShouldReplaceChangedFilesAndAddNewOnes_WhenAnOlderExtensionIsDeployed()
    {
        CreateSourceFile("manifest.json", ManifestContent);
        CreateSourceFile(Path.Combine("Icons", "on.png"), "png");
        CreateTargetFile("manifest.json", "old");

        CreateSut(loadsFromExtensionProject: false).EnsureExtensionIsDeployed();

        File.ReadAllText(Path.Combine(_target, "manifest.json")).ShouldBe(ManifestContent);
        File.ReadAllText(Path.Combine(_target, "Icons", "on.png")).ShouldBe("png");
    }

    [Fact]
    public void EnsureExtensionIsDeployed_ShouldReplaceAFileOfTheSameSize_WhenItsContentDiffers()
    {
        CreateSourceFile("background.js", "new");
        CreateTargetFile("background.js", "old");

        CreateSut(loadsFromExtensionProject: false).EnsureExtensionIsDeployed();

        File.ReadAllText(Path.Combine(_target, "background.js")).ShouldBe("new");
    }

    [Fact]
    public void EnsureExtensionIsDeployed_ShouldCompleteAnInterruptedCopy()
    {
        CreateSourceFile("background.js", "console.log('complete');");
        CreateTargetFile("background.js", "console.lo");

        CreateSut(loadsFromExtensionProject: false).EnsureExtensionIsDeployed();

        File.ReadAllText(Path.Combine(_target, "background.js")).ShouldBe("console.log('complete');");
    }

    [Fact]
    public void EnsureExtensionIsDeployed_ShouldNotRewriteFilesThatAreUpToDate()
    {
        var lastWrite = new DateTime(2025, 1, 1, 12, 0, 0, DateTimeKind.Utc);
        CreateSourceFile("manifest.json", ManifestContent);
        CreateTargetFile("manifest.json", ManifestContent);
        File.SetLastWriteTimeUtc(Path.Combine(_target, "manifest.json"), lastWrite);

        CreateSut(loadsFromExtensionProject: false).EnsureExtensionIsDeployed();

        File.GetLastWriteTimeUtc(Path.Combine(_target, "manifest.json")).ShouldBe(lastWrite);
    }

    [Fact]
    public void EnsureExtensionIsDeployed_ShouldKeepTheDeployedSettings()
    {
        CreateSourceFile("tab_restarter_config.json", """{ "ZIEL_URL": "https://www.ebesucher.de/surfbar/" }""");
        CreateTargetFile("tab_restarter_config.json", """{ "ZIEL_URL": "https://www.ebesucher.de/surfbar/Surf" }""");

        CreateSut(loadsFromExtensionProject: false).EnsureExtensionIsDeployed();

        File.ReadAllText(Path.Combine(_target, "tab_restarter_config.json"))
            .ShouldBe("""{ "ZIEL_URL": "https://www.ebesucher.de/surfbar/Surf" }""");
    }

    [Fact]
    public void EnsureExtensionIsDeployed_ShouldCopyTheSettingsTemplate_WhenNoSettingsAreDeployedYet()
    {
        CreateSourceFile("tab_restarter_config.json", """{ "ZIEL_URL": "https://www.ebesucher.de/surfbar/" }""");
        CreateTargetFile("manifest.json", ManifestContent);

        CreateSut(loadsFromExtensionProject: false).EnsureExtensionIsDeployed();

        File.ReadAllText(Path.Combine(_target, "tab_restarter_config.json"))
            .ShouldBe("""{ "ZIEL_URL": "https://www.ebesucher.de/surfbar/" }""");
    }

    [Fact]
    public void EnsureExtensionIsDeployed_ShouldReplaceASettingsFileInASubFolder()
    {
        CreateSourceFile(Path.Combine("data", "tab_restarter_config.json"), "new");
        CreateTargetFile(Path.Combine("data", "tab_restarter_config.json"), "old");

        CreateSut(loadsFromExtensionProject: false).EnsureExtensionIsDeployed();

        File.ReadAllText(Path.Combine(_target, "data", "tab_restarter_config.json")).ShouldBe("new");
    }

    [Fact]
    public void EnsureExtensionIsDeployed_ShouldKeepFilesThatTheNewExtensionNoLongerHas()
    {
        CreateSourceFile("manifest.json", ManifestContent);
        CreateTargetFile("options.js", "old");

        CreateSut(loadsFromExtensionProject: false).EnsureExtensionIsDeployed();

        File.ReadAllText(Path.Combine(_target, "options.js")).ShouldBe("old");
    }

    [Fact]
    public void EnsureExtensionIsDeployed_ShouldDoNothing_WhenTheAppContainsNoExtension()
    {
        CreateSut(loadsFromExtensionProject: false).EnsureExtensionIsDeployed();

        Directory.Exists(_target).ShouldBeFalse();
    }

    [Fact]
    public void EnsureExtensionIsDeployed_ShouldDeployNothing_WhenTheExtensionIsLoadedFromTheProject()
    {
        CreateSourceFile("manifest.json", ManifestContent);

        CreateSut(loadsFromExtensionProject: true).EnsureExtensionIsDeployed();

        Directory.Exists(_target).ShouldBeFalse();
        Directory.Exists(Path.Combine(_solution, "eBRestarter.TabRestarterExtension")).ShouldBeFalse();
    }

    private AdapterWindowsBrowserExtensionDeploymentProvider CreateSut(bool loadsFromExtensionProject) =>
        new(_pathProvider, _applicationBaseDirectory, loadsFromExtensionProject);

    private void CreateSourceFile(string relativePath, string content) => CreateFile(_source, relativePath, content);

    private void CreateTargetFile(string relativePath, string content) => CreateFile(_target, relativePath, content);

    private static void CreateFile(string folder, string relativePath, string content)
    {
        string path = Path.Combine(folder, relativePath);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, content);
    }
}
