namespace eBRestarter.Core.Application.Platform.Ports.Outbound;

public interface IOutboundPortOsAppPathProvider
{
    string RetrieveAppDataPath();

    /// <summary>
    /// Folder for downloaded browser installers. Only eBRestarter writes into it, unlike the user's Downloads folder,
    /// where other files could be loaded by an installer, and which the user may have moved.
    /// </summary>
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
