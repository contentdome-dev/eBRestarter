using System.Globalization;
using Microsoft.Extensions.Logging;
using eBRestarter.Application.Browsers.ObjectArchetypes.DTOs;
using eBRestarter.Application.Platform.Ports.Outbound;
using eBRestarter.Infrastructure.Browsers.BehavioralComponents.Extensions;
using eBRestarter.Infrastructure.Browsers.BehavioralComponents.Services;
using eBRestarter.Infrastructure.Browsers.ObjectArchetypes.Models;

namespace eBRestarter.Infrastructure.Browsers.Adapters.Outbound.Chromium;

public abstract class AdapterChromiumBrowserBaseWrapper : AdapterBrowserBaseWrapper
{
    private const string AppPathsRegistryKeyPattern = @"SOFTWARE\Microsoft\Windows\CurrentVersion\App Paths\{0}";
    private const string CacheDataSubPath = "Cache_Data";
    private const string CacheSubPath = "Cache";
    private const string CodeCacheSubPath = "Code Cache";
    private const string DefaultProfileFolderName = "Default";
    private const string ExtensionsFolderName = "Extensions";
    private const string GpuCacheSubPath = "GPUCache";
    private const string IndexedDbSubPath = "IndexedDB";
    private const string LocalAppDataEnvVar = "LocalAppData";
    private const string LocalStorageSubPath = "Local Storage";
    private const string MachineUninstallRegistryKeyPattern = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\{0}";
    private const string NetworkSubPath = "Network";
    private const string ProfileFolderSearchPattern = "Profile *";
    private const string ProgramFilesEnvVar = "ProgramFiles";
    private const string ProgramFilesX86EnvVar = "ProgramFiles(x86)";
    private const string ServiceWorkerSubPath = "Service Worker";
    private const string SessionStorageSubPath = "Session Storage";
    private const string StartMenuInternetRegistryKeyPattern = @"SOFTWARE\Clients\StartMenuInternet\{0}\shell\open\command";
    private const string UserUninstallRegistryKeyPattern = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\{0}";
    private const string Wow64UninstallRegistryKeyPattern = @"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall\{0}";

    protected AdapterChromiumBrowserBaseWrapper(
        IOutboundPortOsProcessControl processControlPort,
        IOutboundPortSystemConfigurationRepository settingsPort,
        IOutboundPortFileSystem fileSystemPort,
        IBrowserProcessService processService,
        IOutboundPortOsAppPathProvider storagePaths,
        ILogger logger,
        ChromiumBrowserDescriptor descriptor)
        : base(
            processControlPort,
            settingsPort,
            fileSystemPort,
            processService,
            storagePaths,
            logger,
            descriptor)
    {
        ArgumentNullException.ThrowIfNull(descriptor);

        BrowserRegistryName = descriptor.BrowserRegistryName;
        ExeFileName = descriptor.ExeFileName;
        ExtensionId = descriptor.ExtensionId;
        ProgramFilesSubPath = descriptor.ProgramFilesSubPath;
        UninstallSubKey = descriptor.UninstallSubKey;
    }


    protected string BrowserRegistryName { get; }
    protected string ExeFileName { get; }
    protected string ExtensionId { get; }
    protected string ProgramFilesSubPath { get; }
    protected string UninstallSubKey { get; }

    public override bool IsExtensionInstalled(string? extensionId = null)
    {
        string idToCheck = string.IsNullOrWhiteSpace(extensionId) ? ExtensionId : extensionId;

        if (string.IsNullOrWhiteSpace(idToCheck))
        {
            return false;
        }

        BrowserPaths paths = ResolvePaths();

        if (paths.ExtensionsDirs is not { Count: > 0 })
        {
            return false;
        }

        // Chromium keeps every installed extension in a folder named after its ID below "Extensions".
        return paths.ExtensionsDirs.Exists(extensionsDir => _fileSystemPort.DirectoryExists(_fileSystemPort.CombinePaths(extensionsDir, idToCheck)));
    }

    public override BrowserPaths ResolvePaths()
    {
        string userDataRoot = ProfileDirectory;

        List<string> cacheDirs = [];
        List<string> cookiesDirs = [];
        List<string> extensionsDirs = [];
        List<string> allProfileFolders = [];

        string defaultPath = _fileSystemPort.CombinePaths(userDataRoot, DefaultProfileFolderName);

        if (_fileSystemPort.DirectoryExists(defaultPath))
        {
            allProfileFolders.Add(defaultPath);
        }

        try
        {
            string[] profileDirectories = _fileSystemPort.GetDirectories(userDataRoot, ProfileFolderSearchPattern);

            allProfileFolders.AddRange(profileDirectories);
        }
        catch (Exception exception)
        {
            _logger.LogBrowserProfileDiscoveryFailed(exception, userDataRoot);
        }

        foreach (string profilePath in allProfileFolders)
        {
            cacheDirs.Add(_fileSystemPort.CombinePaths(profilePath, CacheSubPath, CacheDataSubPath));
            cacheDirs.Add(_fileSystemPort.CombinePaths(profilePath, ServiceWorkerSubPath));
            cacheDirs.Add(_fileSystemPort.CombinePaths(profilePath, CodeCacheSubPath));
            cacheDirs.Add(_fileSystemPort.CombinePaths(profilePath, GpuCacheSubPath));

            cookiesDirs.Add(_fileSystemPort.CombinePaths(profilePath, IndexedDbSubPath));
            cookiesDirs.Add(_fileSystemPort.CombinePaths(profilePath, NetworkSubPath));
            cookiesDirs.Add(_fileSystemPort.CombinePaths(profilePath, LocalStorageSubPath));
            cookiesDirs.Add(_fileSystemPort.CombinePaths(profilePath, SessionStorageSubPath));

            extensionsDirs.Add(_fileSystemPort.CombinePaths(profilePath, ExtensionsFolderName));
        }

        return new BrowserPaths(cacheDirs, cookiesDirs, extensionsDirs);
    }


    /// <summary>
    /// <c>--user-data-dir</c> starts a separate browser instance with its own profile, independent of the
    /// windows the user has open with the default profile.
    /// </summary>
    protected override string BuildStartArguments(string profileDirectory, string quotedUrl)
    {
        return $"--user-data-dir=\"{profileDirectory}\" --no-first-run --no-default-browser-check {quotedUrl}";
    }

    protected override List<string> RetrieveExecutablePaths()
    {
        List<string> paths = [];

        string appPathKey = string.Format(CultureInfo.InvariantCulture, AppPathsRegistryKeyPattern, ExeFileName);

        string? appPath = _settingsPort.GetSystemValue(appPathKey, string.Empty)?.ToString();

        if (string.IsNullOrEmpty(appPath) is false)
        {
            paths.Add(appPath);
        }

        string clientKey = string.Format(CultureInfo.InvariantCulture, StartMenuInternetRegistryKeyPattern, BrowserRegistryName);

        string? clientPath = _settingsPort.GetSystemValue(clientKey, string.Empty)?.ToString();

        if (string.IsNullOrEmpty(clientPath) is false)
        {
            paths.Add(clientPath.Replace("\"", string.Empty, StringComparison.Ordinal).Trim());
        }

        AddPathFromUninstallKey(paths, string.Format(CultureInfo.InvariantCulture, MachineUninstallRegistryKeyPattern, UninstallSubKey), ExeFileName, true);
        AddPathFromUninstallKey(paths, string.Format(CultureInfo.InvariantCulture, Wow64UninstallRegistryKeyPattern, UninstallSubKey), ExeFileName, true);
        AddPathFromUninstallKey(paths, string.Format(CultureInfo.InvariantCulture, UserUninstallRegistryKeyPattern, UninstallSubKey), ExeFileName, false);

        string pathPart = _fileSystemPort.CombinePaths(ProgramFilesSubPath, ExeFileName);

        paths.Add(_fileSystemPort.CombinePaths(_fileSystemPort.ResolveEnvironmentPath(ProgramFilesEnvVar), pathPart));
        paths.Add(_fileSystemPort.CombinePaths(_fileSystemPort.ResolveEnvironmentPath(ProgramFilesX86EnvVar), pathPart));
        paths.Add(_fileSystemPort.CombinePaths(_fileSystemPort.ResolveEnvironmentPath(LocalAppDataEnvVar), pathPart));

        return paths.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
    }
}
