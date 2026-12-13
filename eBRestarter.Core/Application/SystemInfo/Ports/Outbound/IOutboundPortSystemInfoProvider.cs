namespace eBRestarter.Application.SystemInfo.Ports.Outbound;

public interface IOutboundPortSystemInfoProvider
{
    string RetrieveCurrentStandardBrowserName();
    string RetrieveCurrentOsBuildVersion();
    string RetrieveCurrentOsDisplayVersion();
    bool IsUserAdministrator();
    string RetrieveCurrentUserName();
    string RetrieveCurrentDomainName();
}


