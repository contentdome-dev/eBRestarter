using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Testing;
using NSubstitute;
using Shouldly;
using eBRestarter.Application.Common.ObjectArchetypes.Constants;
using eBRestarter.Application.Platform.Ports.Outbound;
using eBRestarter.Infrastructure.Browsers.Adapters.Outbound;
using eBRestarter.XUnit.Test.Shared.TestDoubles;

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
    private readonly FakeLogger<AdapterWindowsBrowserExtensionDeploymentProvider> _logger = new();
    private readonly IOutboundPortAppPathProvider _pathProvider = Substitute.For<IOutboundPortAppPathProvider>();
    private readonly string _project;
    private readonly string _root = Path.Combine(Path.GetTempPath(), $"eB_Mutation_Extension_{Guid.NewGuid():N}");
    private readonly string _source;
    private readonly string _target;

    public AdapterWindowsBrowserExtensionDeploymentProviderMutationTests()
    {
        _appData = Path.Combine(_root, "AppData");
        string solution = Path.Combine(_root, "Solution");
        _applicationBaseDirectory = Path.Combine(solution, "eBRestarter.Desktop.WinUI3", "bin", "x64", "Release", "net11.0-windows", "win-x64") + Path.DirectorySeparatorChar;
        _project = Path.Combine(solution, "eBRestarter.TabRestarterExtension", "TabRestarterExtension");
        _source = Path.Combine(_applicationBaseDirectory, "TabRestarterExtension");
        _target = Path.Combine(_appData, "TabRestarterExtension");

        Directory.CreateDirectory(_appData);
        Directory.CreateDirectory(_applicationBaseDirectory);
        _pathProvider.RetrieveAppDataDirectory().Returns(_appData);
    }

    public void Dispose()
    {
        if (!Directory.Exists(_root))
        {
            return;
        }

        // A read-only file would stop the recursive delete.
        foreach (string file in Directory.GetFiles(_root, "*", SearchOption.AllDirectories))
        {
            File.SetAttributes(file, FileAttributes.Normal);
        }

        Directory.Delete(_root, recursive: true);
    }

    // The browsers load the deployed copy in every build, so the app never writes the settings into the repository.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void RetrieveExtensionFolderPath_ShouldPointIntoTheApplicationDataFolder(bool deploysFromExtensionProject)
    {
        CreateSut(deploysFromExtensionProject).RetrieveExtensionFolderPath().ShouldBe(_target);
    }

    [Theory]
    [InlineData(false, "app")]
    [InlineData(true, "project")]
    public void EnsureExtensionIsDeployed_ShouldCopyTheExtensionOfTheBuild(bool deploysFromExtensionProject, string expectedOrigin)
    {
        CreateFile(_source, "manifest.json", "app");
        CreateFile(_project, "manifest.json", "project");

        CreateSut(deploysFromExtensionProject).EnsureExtensionIsDeployed();

        File.ReadAllText(Path.Combine(_target, "manifest.json")).ShouldBe(expectedOrigin);
        File.ReadAllText(Path.Combine(_project, "manifest.json")).ShouldBe("project");
    }

    [Fact]
    public void EnsureExtensionIsDeployed_ShouldCopyEveryFileAndFolder_WhenTheExtensionIsNotDeployedYet()
    {
        CreateSourceFile("manifest.json", ManifestContent);
        CreateSourceFile(Path.Combine("icons", "icon-128.png"), "png");
        Directory.CreateDirectory(Path.Combine(_source, "locales", "de"));

        CreateSut().EnsureExtensionIsDeployed();

        File.ReadAllText(Path.Combine(_target, "manifest.json")).ShouldBe(ManifestContent);
        File.ReadAllText(Path.Combine(_target, "icons", "icon-128.png")).ShouldBe("png");
        Directory.Exists(Path.Combine(_target, "locales", "de")).ShouldBeTrue();
    }

    [Fact]
    public void EnsureExtensionIsDeployed_ShouldCreateTheExtensionFolder_WhenTheExtensionIsEmpty()
    {
        Directory.CreateDirectory(_source);

        CreateSut().EnsureExtensionIsDeployed();

        Directory.Exists(_target).ShouldBeTrue();
    }

    [Fact]
    public void EnsureExtensionIsDeployed_ShouldReplaceChangedFilesAndAddNewOnes_WhenAnOlderExtensionIsDeployed()
    {
        CreateSourceFile("manifest.json", ManifestContent);
        CreateSourceFile(Path.Combine("Icons", "on.png"), "png");
        CreateTargetFile("manifest.json", "old");

        CreateSut().EnsureExtensionIsDeployed();

        File.ReadAllText(Path.Combine(_target, "manifest.json")).ShouldBe(ManifestContent);
        File.ReadAllText(Path.Combine(_target, "Icons", "on.png")).ShouldBe("png");
    }

    [Fact]
    public void EnsureExtensionIsDeployed_ShouldReplaceAFileOfTheSameSize_WhenItsContentDiffers()
    {
        CreateSourceFile("background.js", "new");
        CreateTargetFile("background.js", "old");

        CreateSut().EnsureExtensionIsDeployed();

        File.ReadAllText(Path.Combine(_target, "background.js")).ShouldBe("new");
    }

    [Fact]
    public void EnsureExtensionIsDeployed_ShouldCompleteAnInterruptedCopy()
    {
        CreateSourceFile("background.js", "console.log('complete');");
        CreateTargetFile("background.js", "console.lo");

        CreateSut().EnsureExtensionIsDeployed();

        File.ReadAllText(Path.Combine(_target, "background.js")).ShouldBe("console.log('complete');");
    }

    [Fact]
    public void EnsureExtensionIsDeployed_ShouldNotRewriteFilesThatAreUpToDate()
    {
        DateTime lastWrite = new(2025, 1, 1, 12, 0, 0, DateTimeKind.Utc);
        CreateSourceFile("manifest.json", ManifestContent);
        CreateTargetFile("manifest.json", ManifestContent);
        File.SetLastWriteTimeUtc(Path.Combine(_target, "manifest.json"), lastWrite);

        CreateSut().EnsureExtensionIsDeployed();

        File.GetLastWriteTimeUtc(Path.Combine(_target, "manifest.json")).ShouldBe(lastWrite);
    }

    [Fact]
    public void EnsureExtensionIsDeployed_ShouldKeepTheDeployedSettings()
    {
        CreateSourceFile("tab_restarter_config.json", """{ "ZIEL_URL": "https://www.ebesucher.de/surfbar/" }""");
        CreateTargetFile("tab_restarter_config.json", """{ "ZIEL_URL": "https://www.ebesucher.de/surfbar/Surf" }""");

        CreateSut().EnsureExtensionIsDeployed();

        File.ReadAllText(Path.Combine(_target, "tab_restarter_config.json"))
            .ShouldBe("""{ "ZIEL_URL": "https://www.ebesucher.de/surfbar/Surf" }""");
    }

    [Fact]
    public void EnsureExtensionIsDeployed_ShouldKeepTheDeployedSettings_WhenTheExtensionHasNoTemplate()
    {
        CreateSourceFile("manifest.json", ManifestContent);
        CreateTargetFile("tab_restarter_config.json", """{ "ZIEL_URL": "https://www.ebesucher.de/surfbar/Surf" }""");

        CreateSut().EnsureExtensionIsDeployed();

        File.ReadAllText(Path.Combine(_target, "tab_restarter_config.json"))
            .ShouldBe("""{ "ZIEL_URL": "https://www.ebesucher.de/surfbar/Surf" }""");
    }

    [Fact]
    public void EnsureExtensionIsDeployed_ShouldCopyTheSettingsTemplate_WhenNoSettingsAreDeployedYet()
    {
        CreateSourceFile("tab_restarter_config.json", """{ "ZIEL_URL": "https://www.ebesucher.de/surfbar/" }""");
        CreateTargetFile("manifest.json", ManifestContent);

        CreateSut().EnsureExtensionIsDeployed();

        File.ReadAllText(Path.Combine(_target, "tab_restarter_config.json"))
            .ShouldBe("""{ "ZIEL_URL": "https://www.ebesucher.de/surfbar/" }""");
    }

    [Fact]
    public void EnsureExtensionIsDeployed_ShouldReplaceASettingsFileInASubFolder()
    {
        CreateSourceFile(Path.Combine("data", "tab_restarter_config.json"), "new");
        CreateTargetFile(Path.Combine("data", "tab_restarter_config.json"), "old");

        CreateSut().EnsureExtensionIsDeployed();

        File.ReadAllText(Path.Combine(_target, "data", "tab_restarter_config.json")).ShouldBe("new");
    }

    [Fact]
    public void EnsureExtensionIsDeployed_ShouldRemoveFilesThatTheExtensionNoLongerHas()
    {
        CreateSourceFile("manifest.json", ManifestContent);
        CreateSourceFile(Path.Combine("Icons", "on.png"), "png");
        CreateTargetFile("options.js", "old");
        CreateTargetFile(Path.Combine("Icons", "old.png"), "old");
        CreateTargetFile(Path.Combine("data", "tab_restarter_config.json"), "old");

        CreateSut().EnsureExtensionIsDeployed();

        Directory.GetFiles(_target, "*", SearchOption.AllDirectories)
            .Select(file => Path.GetRelativePath(_target, file))
            .Order(StringComparer.Ordinal)
            .ShouldBe(new[] { Path.Combine("Icons", "on.png"), "manifest.json" });
        _logger.Collector.Count.ShouldBe(0);
    }

    [Theory]
    [InlineData(FileAttributes.Hidden)]
    [InlineData(FileAttributes.System)]
    public void EnsureExtensionIsDeployed_ShouldKeepHiddenAndSystemFiles(FileAttributes attributes)
    {
        CreateSourceFile("manifest.json", ManifestContent);
        CreateTargetFile("desktop.ini", "[.ShellClassInfo]");
        File.SetAttributes(Path.Combine(_target, "desktop.ini"), attributes);

        CreateSut().EnsureExtensionIsDeployed();

        File.Exists(Path.Combine(_target, "desktop.ini")).ShouldBeTrue();
    }

    [Fact]
    public void EnsureExtensionIsDeployed_ShouldNotFollowALinkOutOfTheDeployedExtension()
    {
        string outsideFolder = Path.Combine(_root, "Outside");
        CreateFile(outsideFolder, "keep.txt", "keep");
        CreateSourceFile("manifest.json", ManifestContent);
        string link = Path.Combine(_target, "Link");
        DirectoryJunction.Create(link, outsideFolder);

        try
        {
            File.Exists(Path.Combine(link, "keep.txt")).ShouldBeTrue("The junction must lead to the outside folder.");

            CreateSut().EnsureExtensionIsDeployed();

            File.Exists(Path.Combine(outsideFolder, "keep.txt")).ShouldBeTrue();
        }
        finally
        {
            // Without "recursive" only the junction itself is removed, never the files it leads to.
            Directory.Delete(link);
        }
    }

    [Fact]
    public void EnsureExtensionIsDeployed_ShouldWarnAndGoOn_WhenAnOldFileCannotBeRemoved()
    {
        CreateSourceFile("manifest.json", ManifestContent);
        CreateTargetFile("a-locked.js", "old");
        CreateTargetFile("b-old.js", "old");
        File.SetAttributes(Path.Combine(_target, "a-locked.js"), FileAttributes.ReadOnly);

        CreateSut().EnsureExtensionIsDeployed();

        File.Exists(Path.Combine(_target, "a-locked.js")).ShouldBeTrue();
        File.Exists(Path.Combine(_target, "b-old.js")).ShouldBeFalse();
        FakeLogRecord entry = _logger.Collector.GetSnapshot().ShouldHaveSingleItem();
        entry.Id.Id.ShouldBe(LogEventIds.UserInterface.ExtensionObsoleteFileNotRemoved);
        entry.Level.ShouldBe(LogLevel.Warning);
        entry.Exception.ShouldBeOfType<UnauthorizedAccessException>();
        entry.Message.ShouldContain("a-locked.js");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void EnsureExtensionIsDeployed_ShouldDoNothing_WhenTheBuildContainsNoExtension(bool deploysFromExtensionProject)
    {
        CreateSut(deploysFromExtensionProject).EnsureExtensionIsDeployed();

        Directory.Exists(_target).ShouldBeFalse();
    }

    private AdapterWindowsBrowserExtensionDeploymentProvider CreateSut(bool deploysFromExtensionProject = false) =>
        new(_pathProvider, _logger, _applicationBaseDirectory, deploysFromExtensionProject);

    private void CreateSourceFile(string relativePath, string content)
    {
        CreateFile(_source, relativePath, content);
    }

    private void CreateTargetFile(string relativePath, string content)
    {
        CreateFile(_target, relativePath, content);
    }

    private static void CreateFile(string folder, string relativePath, string content)
    {
        string path = Path.Combine(folder, relativePath);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, content);
    }
}
