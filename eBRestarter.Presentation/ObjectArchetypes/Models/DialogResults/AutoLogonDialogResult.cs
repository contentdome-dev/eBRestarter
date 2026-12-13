using eBRestarter.Application.AutoLogon.ObjectArchetypes.DTOs;

namespace eBRestarter.Presentation.ObjectArchetypes.Models.DialogResults;

public sealed class AutoLogonDialogResult
{
    public bool IsDeactivateAction { get; set; }

    public bool DisablePasswordlessMode { get; set; }

    public bool RestorePasswordlessMode { get; set; }

    public AutoLogonCredentials? Credentials { get; set; }

    public static AutoLogonDialogResult Deactivate(bool restorePasswordlessMode = false)
    {
        return new()
        {
            IsDeactivateAction = true,
            RestorePasswordlessMode = restorePasswordlessMode
        };
    }

    public static AutoLogonDialogResult Save(AutoLogonCredentials creds, bool disablePasswordlessMode = false)
    {
        return new()
        {
            IsDeactivateAction = false,
            Credentials = creds,
            DisablePasswordlessMode = disablePasswordlessMode
        };
    }

    public static AutoLogonDialogResult? Cancel()
    {
        return null;
    }
}