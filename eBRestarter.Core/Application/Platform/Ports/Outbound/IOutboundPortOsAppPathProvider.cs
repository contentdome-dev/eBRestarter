namespace eBRestarter.Core.Application.Platform.Ports.Outbound;

public interface IOutboundPortOsAppPathProvider
{
    string RetrieveAppDataPath();

    string RetrieveDownloadsPath();

    string RetrieveConfigFilePath();

    /// <summary>
    /// Folder of the log files.
    /// </summary>
    string RetrieveLogDirectoryPath();

    /// <summary>
    /// Root folder of the dedicated browser profiles (one sub folder per browser).
    /// </summary>
    string RetrieveBrowserProfilesPath();
}
