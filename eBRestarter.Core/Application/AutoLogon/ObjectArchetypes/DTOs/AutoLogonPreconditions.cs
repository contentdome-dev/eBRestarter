namespace eBRestarter.Core.Application.AutoLogon.ObjectArchetypes.DTOs;

public sealed record AutoLogonPreconditions(
    string CurrentUser,
    string CurrentDomain,
    bool IsPasswordlessAuthEnabled,
    bool IsAdministrator);
