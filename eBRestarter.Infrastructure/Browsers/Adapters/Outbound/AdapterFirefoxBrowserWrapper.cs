using System.Globalization;
using Microsoft.Extensions.Logging;
using eBRestarter.Application.Browsers.ObjectArchetypes.DTOs;
using eBRestarter.Application.Browsers.ObjectArchetypes.Enums;
using eBRestarter.Application.Platform.Ports.Outbound;
using eBRestarter.Infrastructure.Browsers.BehavioralComponents.Services;
using eBRestarter.Infrastructure.Common.ObjectArchetypes.Constants;

namespace eBRestarter.Infrastructure.Browsers.Adapters.Outbound;

public sealed partial class AdapterFirefoxBrowserWrapper
    : AdapterBrowserBaseWrapper
{
    private const string Cache2EntriesSubPath = @"cache2\entries";
    private const string CookieDatabaseFileName = "cookies.sqlite";
    private const string DefaultDisplayName = "Firefox";
    private const string DefaultIconPath = "ms-appx:///Resources/Visuals/Icons/Intersection/fa_firefox.png";
    private const string DefaultProcessName = "firefox";
    private const string DefaultRegistryKeyVersion = @"Software\Mozilla\Mozilla Firefox";
    private const string EbesucherAddOnNameForFirefox = "{76e6445a-74a5-4c26-9afc-95dae514cb77}.xpi";
    private const string ExtensionsFolderName = "extensions";
    private const string FirefoxExeSubPath = @"Mozilla Firefox\firefox.exe";
    private const string FirefoxRegistryCurrentVersionValueName = "CurrentVersion";
    private const string FirefoxRegistryMainSubKeyPattern = @"{0}\{1}\Main";
    private const string FirefoxRegistryPathToExeValueName = "PathToExe";
    private const string FirefoxRegistryRootKey = @"Software\Mozilla\Mozilla Firefox";
    private const string LocalAppDataEnvVar = "LocalAppData";
    private const string ProfileDefaultExtension = ".xpi";
    private const string ProgramFilesEnvVar = "ProgramFiles";
    private const string ProgramFilesX86EnvVar = "ProgramFiles(x86)";
    private const string StartupCacheFolderName = "startupCache";
    private const string StorageDefaultSubPath = @"storage\default";

    /// <summary>
    /// The cookie database and its -wal and -shm files, in which SQLite keeps the latest changes.
    /// </summary>
    private static readonly string[] CookieFileNames =
    [
        CookieDatabaseFileName,
        $"{CookieDatabaseFileName}-wal",
        $"{CookieDatabaseFileName}-shm"
    ];

    public AdapterFirefoxBrowserWrapper(
        IOutboundPortOsProcessControl processControlPort,
        IOutboundPortSystemConfigurationRepository settingsPort,
        IOutboundPortFileSystem fileSystemPort,
        IBrowserProcessService processService,
        IOutboundPortOsAppPathProvider storagePaths,
        ILogger<AdapterFirefoxBrowserWrapper> logger)
        : base(
            processControlPort,
            settingsPort,
            fileSystemPort,
            processService,
            storagePaths,
            logger)
    {
    }

    public override string DisplayName => DefaultDisplayName;
    public override string DownloadUrl => WebLinks.FirefoxDownloadLink;
    public override string ExtensionInstallUrl => WebLinks.FirefoxEVisitorAddOnLink;
    public override string IconPath => DefaultIconPath;
    protected override string ProcessName => DefaultProcessName;
    protected override string RegistryKeyVersion => DefaultRegistryKeyVersion;

    public override BrowserType Type => BrowserType.Firefox;

    protected override List<string> ExecutablePaths
    {
        get
        {
            List<string> paths = [];

            string? hkcuPath = RetrievePathFromMozillaRegistry(false);

            if (!string.IsNullOrEmpty(hkcuPath))
            {
                paths.Add(hkcuPath);
            }

            string? hklmPath = RetrievePathFromMozillaRegistry(true);

            if (!string.IsNullOrEmpty(hklmPath))
            {
                paths.Add(hklmPath);
            }

            paths.Add(_fileSystemPort.CombinePaths(_fileSystemPort.ResolveEnvironmentPath(ProgramFilesEnvVar), FirefoxExeSubPath));
            paths.Add(_fileSystemPort.CombinePaths(_fileSystemPort.ResolveEnvironmentPath(ProgramFilesX86EnvVar), FirefoxExeSubPath));
            paths.Add(_fileSystemPort.CombinePaths(_fileSystemPort.ResolveEnvironmentPath(LocalAppDataEnvVar), FirefoxExeSubPath));

            return [.. paths.Distinct(StringComparer.OrdinalIgnoreCase)];
        }
    }

    public override bool IsExtensionInstalled(string? extensionId = null)
    {
        BrowserPaths paths = ResolvePaths();

        if (paths.ExtensionsDirs is not { Count: > 0 })
        {
            return false;
        }

        string idToCheck;
        if (string.IsNullOrWhiteSpace(extensionId))
        {
            idToCheck = EbesucherAddOnNameForFirefox.TrimStart('\\');
        }
        else
        {
            idToCheck = extensionId;
        }

        foreach (string extensionsDir in paths.ExtensionsDirs)
        {
            if (!_fileSystemPort.DirectoryExists(extensionsDir))
            {
                continue;
            }

            string xpiPath = _fileSystemPort.CombinePaths(extensionsDir, idToCheck);

            if (_fileSystemPort.FileExists(xpiPath))
            {
                return true;
            }

            string folderName = idToCheck.Replace(ProfileDefaultExtension, string.Empty, StringComparison.OrdinalIgnoreCase);
            string folderPath = _fileSystemPort.CombinePaths(extensionsDir, folderName);

            if (_fileSystemPort.DirectoryExists(folderPath))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Firefox started with <c>-profile</c> keeps profile data and cache in the same directory.
    /// </summary>
    public override BrowserPaths ResolvePaths()
    {
        string profileDirectory = ProfileDirectory;

        List<string> cacheDirs =
        [
            _fileSystemPort.CombinePaths(profileDirectory, Cache2EntriesSubPath),
            _fileSystemPort.CombinePaths(profileDirectory, StartupCacheFolderName),
        ];
        List<string> cookiesDirs = [_fileSystemPort.CombinePaths(profileDirectory, StorageDefaultSubPath)];
        List<string> extensionsDirs = [_fileSystemPort.CombinePaths(profileDirectory, ExtensionsFolderName)];

        return new BrowserPaths(cacheDirs, cookiesDirs, extensionsDirs)
        {
            CookieFiles = [.. CookieFileNames.Select(fileName => _fileSystemPort.CombinePaths(profileDirectory, fileName))]
        };
    }

    /// <summary>
    /// <c>-profile</c> starts (or reuses) the Firefox instance of the dedicated profile; an instance the
    /// user runs with the default profile is not affected.
    /// </summary>
    protected override string BuildStartArguments(string profileDirectory, string quotedUrl) =>
        $"-profile \"{profileDirectory}\" {quotedUrl}";

    private string? RetrievePathFromMozillaRegistry(bool isHklm)
    {
        object? currentVersionObj = ReadRegistryValue(isHklm, FirefoxRegistryRootKey, FirefoxRegistryCurrentVersionValueName);

        if (currentVersionObj is null)
        {
            return null;
        }

        string currentVersion = currentVersionObj.ToString()!;
        string mainKeyPath = string.Format(CultureInfo.InvariantCulture, FirefoxRegistryMainSubKeyPattern, FirefoxRegistryRootKey, currentVersion);

        object? pathToExeObj = ReadRegistryValue(isHklm, mainKeyPath, FirefoxRegistryPathToExeValueName);

        return pathToExeObj?.ToString();
    }
}
