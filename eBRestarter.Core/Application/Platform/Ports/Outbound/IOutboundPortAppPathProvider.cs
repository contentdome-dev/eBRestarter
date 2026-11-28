namespace eBRestarter.Core.Application.Platform.Ports.Outbound;

public interface IOutboundPortAppPathProvider
{
    string RetrieveAppDataDirectory();
    string RetrieveLocalAppDataDirectory();
    string RetrieveUserProfileDirectory();
    string RetrieveProgramFilesDirectory();
    string RetrieveProgramFilesX86Directory();
}


