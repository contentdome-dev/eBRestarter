using System.DirectoryServices.AccountManagement;

namespace eBRestarter.Infrastructure.AutoLogon.BehavioralComponents.Wrappers.Interfaces;

/// <summary>
/// Validates credentials against a Windows directory (local accounts, the domain or an application directory).
/// Only this wrapper calls Windows; the choice of the directory stays in the adapter.
/// </summary>
public interface IPrincipalContextWrapper
{
    /// <summary>
    /// Validates <paramref name="username"/> and <paramref name="password"/> against the directory of
    /// <paramref name="contextType"/>. A <see langword="null"/> <paramref name="domain"/> uses the default of the
    /// context type. A rejected password counts as a failed logon and can lock the account.
    /// </summary>
    bool ValidateCredentials(ContextType contextType, string? domain, string username, string password);
}
