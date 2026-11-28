namespace eBRestarter.Core.Application.Platform.Ports.Outbound;

public interface IOutboundPortOsAppPathProvider
{
    string RetrieveAppDataPath();

    string RetrieveDownloadsPath();

    string RetrieveConfigFilePath();

    string RetrieveLogFilePath();

    /// <summary>
    /// Root folder of the dedicated browser profiles (one sub folder per browser).
    /// </summary>
    string RetrieveBrowserProfilesPath();
}
