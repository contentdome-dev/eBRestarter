namespace eBRestarter.Presentation.ObjectArchetypes.DTOs.Presentation;

/// <summary>
/// Initial state of the auto-logon dialog.
/// </summary>
/// <param name="Username">Prefilled user name.</param>
/// <param name="Domain">Prefilled domain.</param>
/// <param name="OfferRestorePasswordless">Shows the option to switch the Windows Hello requirement on again.</param>
/// <param name="ShowAdminWarning">Explains that only an administrator can switch off the Windows Hello requirement.</param>
/// <param name="CanSave">Enables the button that saves the auto-logon.</param>
/// <param name="OfferDisablePasswordless">Shows the option to switch off the Windows Hello requirement, checked.</param>
public sealed record AutoLogonDialogLayout(
    string Username,
    string Domain,
    bool OfferRestorePasswordless,
    bool ShowAdminWarning,
    bool CanSave,
    bool OfferDisablePasswordless);
