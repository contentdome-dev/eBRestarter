using System;
using System.IO;
using Microsoft.Extensions.DependencyInjection;
using eBRestarter.Core.Application.Browsers.Ports.Outbound;
using eBRestarter.Core.Application.Platform.Ports.Outbound;
using eBRestarter.Infrastructure.Browsers.ObjectArchetypes.Constants;

namespace eBRestarter.Infrastructure.Browsers.Adapters.Outbound;

public sealed class AdapterWindowsBrowserExtensionDeploymentProvider : IOutboundPortBrowserExtensionDeployment, IOutboundPortBrowserExtensionPathProvider
{
    private const string AllDirectoriesSearchPattern = "*";
    private const string AllFilesSearchPattern = "*.*";
    private const string DebugSolutionRelativePath = @"..\..\..\..\..\..\";
    private const string ExtensionFolderName = "TabRestarterExtension";
    private const string ExtensionProjectFolderName = "eBRestarter.TabRestarterExtension";

#if DEBUG
    private const bool LoadsFromExtensionProjectInThisBuild = true;
#else
    private const bool LoadsFromExtensionProjectInThisBuild = false;
#endif

    private readonly string _applicationBaseDirectory;
    private readonly bool _loadsFromExtensionProject;
    private readonly IOutboundPortAppPathProvider _pathProvider;


    [ActivatorUtilitiesConstructor]
    public AdapterWindowsBrowserExtensionDeploymentProvider(IOutboundPortAppPathProvider pathProvider)
        : this(pathProvider, AppDomain.CurrentDomain.BaseDirectory, LoadsFromExtensionProjectInThisBuild)
    {
    }

    /// <param name="pathProvider">Provides the roaming application data folder the extension is deployed to.</param>
    /// <param name="applicationBaseDirectory">Folder of the app; contains the extension folder that is deployed.</param>
    /// <param name="loadsFromExtensionProject">
    /// <see langword="true"/> in Debug builds: the browsers load the extension straight from the extension project of
    /// the solution, six folders above <paramref name="applicationBaseDirectory"/>, and nothing is deployed.
    /// </param>
    public AdapterWindowsBrowserExtensionDeploymentProvider(IOutboundPortAppPathProvider pathProvider, string applicationBaseDirectory, bool loadsFromExtensionProject)
    {
        _pathProvider = pathProvider;
        _applicationBaseDirectory = applicationBaseDirectory;
        _loadsFromExtensionProject = loadsFromExtensionProject;
    }


    /// <summary>
    /// Copies every file of the extension that the deployed copy lacks or that differs there, so the extension of a
    /// newer app version replaces the old one and an interrupted copy is completed on the next call. The deployed
    /// settings file stays, because the app writes the user's settings into it.
    /// </summary>
    public void EnsureExtensionIsDeployed()
    {
        if (_loadsFromExtensionProject)
        {
            return;
        }

        string sourcePath = Path.Combine(_applicationBaseDirectory, ExtensionFolderName);

        if (!Directory.Exists(sourcePath))
        {
            return;
        }

        string targetPath = RetrieveExtensionFolderPath();
        Directory.CreateDirectory(targetPath);
        CopyChangedFiles(sourcePath, targetPath);
    }

    public string RetrieveExtensionFolderPath()
    {
        if (_loadsFromExtensionProject)
        {
            // Navigate 6 directory levels up from the build output to reach the solution root directory.
            var solutionDirectory = Path.GetFullPath(Path.Combine(_applicationBaseDirectory, DebugSolutionRelativePath));
            return Path.Combine(solutionDirectory, ExtensionProjectFolderName, ExtensionFolderName);
        }

        return Path.Combine(_pathProvider.RetrieveAppDataDirectory(), ExtensionFolderName);
    }

    private static void CopyChangedFiles(string sourceDir, string targetDir)
    {
        foreach (var dirPath in Directory.GetDirectories(sourceDir, AllDirectoriesSearchPattern, SearchOption.AllDirectories))
        {
            var relativePath = Path.GetRelativePath(sourceDir, dirPath);
            Directory.CreateDirectory(Path.Combine(targetDir, relativePath));
        }

        foreach (var sourceFile in Directory.GetFiles(sourceDir, AllFilesSearchPattern, SearchOption.AllDirectories))
        {
            var relativePath = Path.GetRelativePath(sourceDir, sourceFile);
            var targetFile = Path.Combine(targetDir, relativePath);

            if (File.Exists(targetFile) && (IsSettingsFile(relativePath) || HaveSameContent(sourceFile, targetFile)))
            {
                continue;
            }

            File.Copy(sourceFile, targetFile, overwrite: true);
        }
    }

    private static bool IsSettingsFile(string relativePath) =>
        string.Equals(relativePath, TabRestarterExtensionFiles.ConfigFileName, StringComparison.OrdinalIgnoreCase);

    private static bool HaveSameContent(string firstFile, string secondFile) =>
        new FileInfo(firstFile).Length == new FileInfo(secondFile).Length
        && File.ReadAllBytes(firstFile).AsSpan().SequenceEqual(File.ReadAllBytes(secondFile));
}
