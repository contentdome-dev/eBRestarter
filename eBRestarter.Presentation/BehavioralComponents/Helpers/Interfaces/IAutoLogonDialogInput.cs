using eBRestarter.Core.Application.AutoLogon.ObjectArchetypes.DTOs;

namespace eBRestarter.Presentation.BehavioralComponents.Helpers.Interfaces;

/// <summary>
/// What the user entered in the auto-logon dialog.
/// </summary>
public interface IAutoLogonDialogInput
{
    bool DisablePasswordlessMode { get; }

    bool RestorePasswordlessMode { get; }

    AutoLogonCredentials GetCredentials();
}
