using System;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml.Controls;
using eBRestarter.Presentation.UIStateComponents.ViewModels.Dialogs;

namespace eBRestarter.Desktop.WinUI3.VisualUIComponents.Dialogs;

public sealed partial class InstallAddOnDialog : ContentDialog
{
    public ViewModelInstallAddOn ViewModelInstallAddOn { get; }

    public InstallAddOnDialog()
    {
        InitializeComponent();

        ViewModelInstallAddOn = App.AppHost!.Services.GetRequiredService<Func<ViewModelInstallAddOn>>()();

        DataContext = ViewModelInstallAddOn;

        Closed += (_, _) => ViewModelInstallAddOn.Dispose();
    }
}
