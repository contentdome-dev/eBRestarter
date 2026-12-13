using eBRestarter.Application.Platform.Ports.Outbound;

namespace eBRestarter.Infrastructure.Platform.Adapters.Outbound;

public sealed class AdapterWindowsAppPathProvider : IOutboundPortAppPathProvider
{
    public string RetrieveAppDataDirectory()
    {
        return Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
    }

    public string RetrieveLocalAppDataDirectory()
    {
        return Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
    }

    public string RetrieveUserProfileDirectory()
    {
        return Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
    }

    public string RetrieveProgramFilesDirectory()
    {
        return Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
    }

    public string RetrieveProgramFilesX86Directory()
    {
        return Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);
    }
}


