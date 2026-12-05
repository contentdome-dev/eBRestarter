using System;
using System.IO;
using System.Runtime.Versioning;
using eBRestarter.Core.Application.Platform.Ports.Outbound;

namespace eBRestarter.Infrastructure.Platform.Adapters.Outbound;

[SupportedOSPlatform("windows")]
public sealed class AdapterWindowsOsAppPathProvider(
    IOutboundPortAppPathProvider pathProvider)
    : IOutboundPortOsAppPathProvider
{

    private const string AppFolderName = "eBRestarter";
    private const string BrowserProfilesFolderName = "BrowserProfiles";
    private const string ConfigFileName = "eBRestarterConfig.json";
    private const string DownloadsFolderName = "Downloads";
    private const string LogFolderName = "logs";
    private const string SkylarFolderName = "Skylar";


    private readonly IOutboundPortAppPathProvider _pathProvider = pathProvider;


    public string RetrieveAppDataPath()
    {
        var localAppData = _pathProvider.RetrieveLocalAppDataDirectory();
        return Path.Combine(localAppData, SkylarFolderName, AppFolderName);
    }

    public string RetrieveConfigFilePath() => Path.Combine(RetrieveAppDataPath(), ConfigFileName);

    public string RetrieveDownloadsPath() => Path.Combine(_pathProvider.RetrieveUserProfileDirectory(), DownloadsFolderName);

    public string RetrieveLogDirectoryPath() => Path.Combine(RetrieveAppDataPath(), LogFolderName);

    public string RetrieveBrowserProfilesPath() => Path.Combine(RetrieveAppDataPath(), BrowserProfilesFolderName);
}
