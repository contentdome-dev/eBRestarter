using eBRestarter.Core.Application.AutoLogon.ObjectArchetypes.Enums;

namespace eBRestarter.Core.Application.AutoLogon.Ports.Outbound;

public interface IOutboundPortActiveDirectoryProvider
{
    bool ValidateCredentials(DirectoryContextScope contextScope, string domain, string username, string password);
}

