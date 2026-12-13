using eBRestarter.Presentation.BehavioralComponents.Helpers.Interfaces;
using eBRestarter.Presentation.ObjectArchetypes.DTOs.Presentation;
using eBRestarter.Presentation.ObjectArchetypes.Enums;
using eBRestarter.Presentation.ObjectArchetypes.Models.DialogResults;

namespace eBRestarter.Presentation.BehavioralComponents.Helpers;

/// <summary>
/// Decisions of the auto-logon dialog. While Windows requires Windows Hello, the auto-logon only works after the
/// requirement is switched off, which needs administrator rights.
/// </summary>
public static class AutoLogonDialogHelper
{
    public static AutoLogonDialogLayout CreateLayout(
        string? username,
        string? domain,
        bool isPasswordlessEnabled,
        bool isAdmin)
    {
        return new(
            Username: username ?? string.Empty,
            Domain: domain ?? string.Empty,
            OfferRestorePasswordless: !isPasswordlessEnabled && isAdmin,
            ShowAdminWarning: isPasswordlessEnabled && !isAdmin,
            CanSave: !isPasswordlessEnabled || isAdmin,
            OfferDisablePasswordless: isPasswordlessEnabled && isAdmin);
    }

    /// <summary>
    /// The primary button saves the auto-logon, the secondary one switches it off, closing the dialog cancels.
    /// The input is only read for the choice that needs it.
    /// </summary>
    public static AutoLogonDialogResult? CreateResult(DialogChoice choice, IAutoLogonDialogInput input)
    {
        return choice switch
        {
            DialogChoice.Primary => AutoLogonDialogResult.Save(input.GetCredentials(), input.DisablePasswordlessMode),
            DialogChoice.Secondary => AutoLogonDialogResult.Deactivate(input.RestorePasswordlessMode),
            _ => null
        };
    }
}
