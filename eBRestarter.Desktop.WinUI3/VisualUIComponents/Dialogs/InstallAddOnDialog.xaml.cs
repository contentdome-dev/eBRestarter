using Microsoft.UI.Xaml.Controls;
using eBRestarter.Presentation.UIStateComponents.ViewModels.Dialogs;

namespace eBRestarter.Desktop.WinUI3.VisualUIComponents.Dialogs;

public sealed partial class InstallAddOnDialog : ContentDialog
{
    public InstallAddOnDialog()
    {
        ViewModelInstallAddOn = App.CreateOwnedViewModel<ViewModelInstallAddOn>();
        DataContext = ViewModelInstallAddOn;

        InitializeComponent();

        Closed += OnDialogClosed;
    }

    public ViewModelInstallAddOn ViewModelInstallAddOn { get; }

    private void OnDialogClosed(ContentDialog sender, ContentDialogClosedEventArgs eventArgs)
    {
        Closed -= OnDialogClosed;
        ViewModelInstallAddOn.Dispose();
    }
}
