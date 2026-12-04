using System.DirectoryServices.AccountManagement;
using eBRestarter.Core.Application.AutoLogon.ObjectArchetypes.Enums;
using eBRestarter.Core.Application.AutoLogon.Ports.Outbound;
using eBRestarter.Infrastructure.AutoLogon.BehavioralComponents.Wrappers;

namespace eBRestarter.Infrastructure.AutoLogon.Adapters.Outbound;

public sealed class AdapterWindowsActiveDirectoryProvider(IPrincipalContextWrapper principalContext) : IOutboundPortActiveDirectoryProvider
{
    private readonly IPrincipalContextWrapper _principalContext = principalContext;

    public bool ValidateCredentials(DirectoryContextScope contextScope, string domain, string username, string password)
    {
        ArgumentNullException.ThrowIfNull(username);
        ArgumentNullException.ThrowIfNull(password);

        var contextType = contextScope switch
        {
            DirectoryContextScope.Domain => ContextType.Domain,
            DirectoryContextScope.ApplicationDirectory => ContextType.ApplicationDirectory,
            _ => ContextType.Machine
        };

        string? targetDomain = string.IsNullOrWhiteSpace(domain) ? null : domain;

        return _principalContext.ValidateCredentials(contextType, targetDomain, username, password);
    }
}
