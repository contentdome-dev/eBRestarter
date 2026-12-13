using eBRestarter.Application.AutoLogon.ObjectArchetypes.Enums;

namespace eBRestarter.Application.AutoLogon.Ports.Outbound;

public interface IOutboundPortActiveDirectoryProvider
{
    bool ValidateCredentials(DirectoryContextScope contextScope, string domain, string username, string password);
}

