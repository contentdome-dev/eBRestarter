using System.DirectoryServices.AccountManagement;
using eBRestarter.Application.AutoLogon.ObjectArchetypes.Enums;
using eBRestarter.Application.AutoLogon.Ports.Outbound;
using eBRestarter.Infrastructure.AutoLogon.BehavioralComponents.Wrappers.Interfaces;

namespace eBRestarter.Infrastructure.AutoLogon.Adapters.Outbound;

public sealed class AdapterWindowsActiveDirectoryProvider : IOutboundPortActiveDirectoryProvider
{
    private readonly IPrincipalContextWrapper _principalContext;

    public AdapterWindowsActiveDirectoryProvider(IPrincipalContextWrapper principalContext)
    {
        _principalContext = principalContext;
    }

    public bool ValidateCredentials(DirectoryContextScope contextScope, string domain, string username, string password)
    {
        ArgumentNullException.ThrowIfNull(username);
        ArgumentNullException.ThrowIfNull(password);

        ContextType contextType = contextScope switch
        {
            DirectoryContextScope.Domain => ContextType.Domain,
            DirectoryContextScope.ApplicationDirectory => ContextType.ApplicationDirectory,
            _ => ContextType.Machine
        };

        string? targetDomain = string.IsNullOrWhiteSpace(domain) ? null : domain;

        return _principalContext.ValidateCredentials(contextType, targetDomain, username, password);
    }
}
