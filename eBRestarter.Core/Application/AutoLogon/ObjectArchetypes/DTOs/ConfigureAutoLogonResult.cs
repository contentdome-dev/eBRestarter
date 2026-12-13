namespace eBRestarter.Application.AutoLogon.ObjectArchetypes.DTOs;

public readonly record struct AutoLogonActivated;

public readonly record struct AutoLogonDeactivated;

public readonly record struct AutoLogonWindowsHelloBlockActive;

public sealed record AutoLogonAdminRequired(string Message);

public sealed record AutoLogonValidationError(string Message);

public sealed record AutoLogonDomainError(string Message);

public sealed record AutoLogonUnexpectedError(string Message);


public readonly union ConfigureAutoLogonResult(
    AutoLogonActivated,
    AutoLogonDeactivated,
    AutoLogonWindowsHelloBlockActive,
    AutoLogonAdminRequired,
    AutoLogonValidationError,
    AutoLogonDomainError,
    AutoLogonUnexpectedError);
