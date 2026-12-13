using System;
using System.IO;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using eBRestarter.Application.Browsers.Ports.Outbound;
using eBRestarter.Application.Common.ObjectArchetypes.Constants;
using eBRestarter.Application.Platform.Ports.Outbound;
using eBRestarter.Infrastructure.Browsers.ObjectArchetypes.Constants;

namespace eBRestarter.Infrastructure.Browsers.Adapters.Outbound;

public sealed partial class AdapterWindowsBrowserExtensionDeploymentProvider : IOutboundPortBrowserExtensionDeployment, IOutboundPortBrowserExtensionPathProvider
{
    private const string AllFilesSearchPattern = "*.*";
    private const string AnyNameSearchPattern = "*";
    private const string DebugSolutionRelativePath = @"..\..\..\..\..\..\";
    private const string ExtensionFolderName = "TabRestarterExtension";
    private const string ExtensionProjectFolderName = "eBRestarter.TabRestarterExtension";

#if DEBUG
    private const bool DeploysFromExtensionProjectInThisBuild = true;
#else
    private const bool DeploysFromExtensionProjectInThisBuild = false;
#endif

    // Only plain files of the deployed copy are removed: a link could lead out of the folder, and the app writes
    // no hidden or system files.
    private static readonly EnumerationOptions DeployedFilesEnumeration = new()
    {
        RecurseSubdirectories = true,
        AttributesToSkip = FileAttributes.ReparsePoint | FileAttributes.Hidden | FileAttributes.System,
    };

    private readonly string _applicationBaseDirectory;
    private readonly bool _deploysFromExtensionProject;
    private readonly ILogger<AdapterWindowsBrowserExtensionDeploymentProvider> _logger;
    private readonly IOutboundPortAppPathProvider _pathProvider;


    [ActivatorUtilitiesConstructor]
    public AdapterWindowsBrowserExtensionDeploymentProvider(
        IOutboundPortAppPathProvider pathProvider,
        ILogger<AdapterWindowsBrowserExtensionDeploymentProvider> logger)
        : this(pathProvider, logger, AppDomain.CurrentDomain.BaseDirectory, DeploysFromExtensionProjectInThisBuild)
    {
    }

    /// <summary>
    /// Initializes the deployment provider with explicit base directory and deployment source settings.
    /// </summary>
    /// <param name="pathProvider">Provides the roaming application data folder the extension is deployed to.</param>
    /// <param name="logger">Receives a warning for each file of an older extension that cannot be removed.</param>
    /// <param name="applicationBaseDirectory">Folder of the app; contains the extension folder that is deployed.</param>
    /// <param name="deploysFromExtensionProject">
    /// <see langword="true"/> in Debug builds, whose output contains no extension: the extension is copied from the
    /// extension project of the solution, six folders above <paramref name="applicationBaseDirectory"/>. The browsers
    /// load the deployed copy in every build, so the app never writes the user's settings into the repository.
    /// </param>
    public AdapterWindowsBrowserExtensionDeploymentProvider(
        IOutboundPortAppPathProvider pathProvider,
        ILogger<AdapterWindowsBrowserExtensionDeploymentProvider> logger,
        string applicationBaseDirectory,
        bool deploysFromExtensionProject)
    {
        _pathProvider = pathProvider;
        _logger = logger;
        _applicationBaseDirectory = applicationBaseDirectory;
        _deploysFromExtensionProject = deploysFromExtensionProject;
    }


    /// <summary>
    /// Copies every file of the extension that the deployed copy lacks or that differs there, and removes the files
    /// that the extension no longer contains. So the extension of a newer app version replaces the old one, and an
    /// interrupted copy is completed on the next call. The deployed settings file stays, because the app writes the
    /// user's settings into it.
    /// </summary>
    public void EnsureExtensionIsDeployed()
    {
        string sourcePath = RetrieveSourceFolderPath();

        if (!Directory.Exists(sourcePath))
        {
            return;
        }

        string targetPath = RetrieveExtensionFolderPath();
        Directory.CreateDirectory(targetPath);
        CopyChangedFiles(sourcePath, targetPath);
        RemoveFilesTheExtensionNoLongerHas(sourcePath, targetPath);
    }

    public string RetrieveExtensionFolderPath() => Path.Combine(_pathProvider.RetrieveAppDataDirectory(), ExtensionFolderName);

    private string RetrieveSourceFolderPath()
    {
        if (!_deploysFromExtensionProject)
        {
            return Path.Combine(_applicationBaseDirectory, ExtensionFolderName);
        }

        // Navigate 6 directory levels up from the build output to reach the solution root directory.
        string solutionDirectory = Path.GetFullPath(Path.Combine(_applicationBaseDirectory, DebugSolutionRelativePath));
        return Path.Combine(solutionDirectory, ExtensionProjectFolderName, ExtensionFolderName);
    }

    private static void CopyChangedFiles(string sourceDir, string targetDir)
    {
        foreach (string dirPath in Directory.GetDirectories(sourceDir, AnyNameSearchPattern, SearchOption.AllDirectories))
        {
            string relativePath = Path.GetRelativePath(sourceDir, dirPath);
            Directory.CreateDirectory(Path.Combine(targetDir, relativePath));
        }

        foreach (string sourceFile in Directory.GetFiles(sourceDir, AllFilesSearchPattern, SearchOption.AllDirectories))
        {
            string relativePath = Path.GetRelativePath(sourceDir, sourceFile);
            string targetFile = Path.Combine(targetDir, relativePath);

            if (File.Exists(targetFile) && (IsSettingsFile(relativePath) || HaveSameContent(sourceFile, targetFile)))
            {
                continue;
            }

            File.Copy(sourceFile, targetFile, overwrite: true);
        }
    }

    private void RemoveFilesTheExtensionNoLongerHas(string sourceDir, string targetDir)
    {
        foreach (string targetFile in Directory.GetFiles(targetDir, AnyNameSearchPattern, DeployedFilesEnumeration))
        {
            string relativePath = Path.GetRelativePath(targetDir, targetFile);

            if (IsSettingsFile(relativePath) || File.Exists(Path.Combine(sourceDir, relativePath)))
            {
                continue;
            }

            try
            {
                File.Delete(targetFile);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                // A leftover file does no harm, and the next call tries again.
                LogObsoleteFileNotRemoved(exception, relativePath);
            }
        }
    }

    private static bool IsSettingsFile(string relativePath)
    {
        return string.Equals(relativePath, TabRestarterExtensionFiles.ConfigFileName, StringComparison.OrdinalIgnoreCase);
    }

    private static bool HaveSameContent(string firstFile, string secondFile)
    {
        if (new FileInfo(firstFile).Length != new FileInfo(secondFile).Length)
        {
            return false;
        }

        byte[] firstBytes = File.ReadAllBytes(firstFile);
        byte[] secondBytes = File.ReadAllBytes(secondFile);
        return firstBytes.AsSpan().SequenceEqual(secondBytes);
    }

    [LoggerMessage(EventId = LogEventIds.UserInterface.ExtensionObsoleteFileNotRemoved, Level = LogLevel.Warning,
        Message = "The file {File} of an older TabRestarter extension could not be removed from the deployed copy.")]
    private partial void LogObsoleteFileNotRemoved(Exception exception, string file);
}
