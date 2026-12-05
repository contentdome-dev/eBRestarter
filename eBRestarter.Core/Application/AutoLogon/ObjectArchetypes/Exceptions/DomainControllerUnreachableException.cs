namespace eBRestarter.Core.Application.AutoLogon.ObjectArchetypes.Exceptions;

/// <summary>
/// The credentials of a domain account could not be checked because no domain controller answered.
/// </summary>
/// <remarks>
/// A separate type, so that only this case is reported as a domain problem and not every failure of the registry
/// or of the secret store.
/// </remarks>
public sealed class DomainControllerUnreachableException : Exception
{
    public DomainControllerUnreachableException()
        : base("No domain controller could be reached to check the credentials.")
    {
    }

    public DomainControllerUnreachableException(string message)
        : base(message)
    {
    }

    public DomainControllerUnreachableException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
