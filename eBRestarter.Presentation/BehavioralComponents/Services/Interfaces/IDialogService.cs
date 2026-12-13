using System.Threading.Tasks;
using eBRestarter.Presentation.ObjectArchetypes.Enums;
using eBRestarter.Presentation.ObjectArchetypes.Models.DialogResults;

namespace eBRestarter.Presentation.BehavioralComponents.Services.Interfaces;

public interface IDialogService
{
    Task ShowMessageAsync(string title, string message, DialogIcon icon = DialogIcon.None);

    Task<bool> ShowYesNoDialogAsync(string title, string message, DialogIcon icon = DialogIcon.Question);

    /// <summary>
    /// Shows a confirmation dialog with customizable confirm and cancel button labels.
    /// </summary>
    /// <param name="yesButtonText">Button text; the localized "Yes" when <see langword="null"/>.</param>
    /// <param name="noButtonText">Button text; the localized "No" when <see langword="null"/>.</param>
    Task<bool> ShowConfirmationAsync(string title, string message, string? yesButtonText = null, string? noButtonText = null);

    Task<AutoLogonDialogResult?> ShowAutoLogonDialogAsync(string defaultUser, string defaultDomain, bool isPasswordlessEnabled, bool isAdmin);

    Task ShowAboutDialogAsync();

    Task ShowInstallAddOnDialogAsync();

    Task ShowInstallAddOnInfoDialogAsync();

    Task ShowActivateApiDialogAsync();

    Task ShowDeleteBrowserContentDialogAsync();

    Task ShowTurnOffEdgeStartupBoostDialogAsync();
}
