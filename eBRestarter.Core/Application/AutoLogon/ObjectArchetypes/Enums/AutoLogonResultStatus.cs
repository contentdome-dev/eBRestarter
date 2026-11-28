namespace eBRestarter.Core.Application.AutoLogon.ObjectArchetypes.Enums;

public enum AutoLogonResultStatus
{
    Activated,

    Deactivated,

    WindowsHelloBlockActive,

    ValidationError,

    DomainError,

    UnexpectedError,

    AdminRequired
}