using System;
using System.IO;
using Microsoft.Extensions.DependencyInjection;
using eBRestarter.Core.Application.Browsers.Ports.Outbound;
using eBRestarter.Core.Application.Platform.Ports.Outbound;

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


    public void EnsureExtensionIsDeployed()
    {
        if (_loadsFromExtensionProject)
        {
            return;
        }

        string targetPath = RetrieveExtensionFolderPath();
        string sourcePath = Path.Combine(_applicationBaseDirectory, ExtensionFolderName);

        if (Directory.Exists(targetPath) || !Directory.Exists(sourcePath))
        {
            return;
        }

        Directory.CreateDirectory(targetPath);
        CopyDirectoryContents(sourcePath, targetPath);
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

    private static void CopyDirectoryContents(string sourceDir, string targetDir)
    {
        foreach (var dirPath in Directory.GetDirectories(sourceDir, AllDirectoriesSearchPattern, SearchOption.AllDirectories))
        {
            var relativePath = Path.GetRelativePath(sourceDir, dirPath);
            Directory.CreateDirectory(Path.Combine(targetDir, relativePath));
        }

        foreach (var newPath in Directory.GetFiles(sourceDir, AllFilesSearchPattern, SearchOption.AllDirectories))
        {
            var relativePath = Path.GetRelativePath(sourceDir, newPath);
            File.Copy(newPath, Path.Combine(targetDir, relativePath), overwrite: true);
        }
    }
}
