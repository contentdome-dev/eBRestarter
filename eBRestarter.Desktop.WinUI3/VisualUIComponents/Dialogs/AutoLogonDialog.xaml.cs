using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using eBRestarter.Application.AutoLogon.ObjectArchetypes.DTOs;
using eBRestarter.Presentation.BehavioralComponents.Helpers;
using eBRestarter.Presentation.BehavioralComponents.Helpers.Interfaces;
using eBRestarter.Presentation.ObjectArchetypes.DTOs.Presentation;

namespace eBRestarter.Desktop.WinUI3.VisualUIComponents.Dialogs;

public sealed partial class AutoLogonDialog : ContentDialog, IAutoLogonDialogInput
{
    public bool DisablePasswordlessMode
    {
        get { return CbDisablePasswordless.IsChecked ?? false; }
    }

    public bool RestorePasswordlessMode
    {
        get { return CbRestorePasswordless.IsChecked ?? false; }
    }


    public AutoLogonDialog()
    {
        InitializeComponent();
    }


    public AutoLogonCredentials GetCredentials()
    {
        return new AutoLogonCredentials(TxtUsername.Text, TxtDomain.Text, PbPassword.Password);
    }

    public void SetDefaults(
        string username,
        string domain,
        bool isPasswordlessEnabled = false,
        bool isAdmin = false)
    {
        AutoLogonDialogLayout layout = AutoLogonDialogHelper.CreateLayout(username, domain, isPasswordlessEnabled, isAdmin);

        TxtUsername.Text = layout.Username;
        TxtDomain.Text = layout.Domain;

        CbRestorePasswordless.Visibility = layout.OfferRestorePasswordless ? Visibility.Visible : Visibility.Collapsed;

        AdminWarningInfoBar.IsOpen = layout.ShowAdminWarning;
        IsPrimaryButtonEnabled = layout.CanSave;

        CbDisablePasswordless.Visibility = layout.OfferDisablePasswordless ? Visibility.Visible : Visibility.Collapsed;
        CbDisablePasswordless.IsChecked = layout.OfferDisablePasswordless;
    }
}
