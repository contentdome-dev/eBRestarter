using eBRestarter.Infrastructure.AutoLogon.BehavioralComponents.Wrappers.Interfaces;
using System.DirectoryServices.AccountManagement;

namespace eBRestarter.Infrastructure.AutoLogon.BehavioralComponents.Wrappers;

public sealed class PrincipalContextWrapper : IPrincipalContextWrapper
{
    public bool ValidateCredentials(ContextType contextType, string? domain, string username, string password)
    {
        using PrincipalContext context = new(contextType, domain);

        return context.ValidateCredentials(username, password);
    }
}
