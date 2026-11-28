using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml.Controls;
using eBRestarter.Presentation.UIStateComponents.ViewModels.Dialogs;

namespace eBRestarter.Desktop.WinUI3.VisualUIComponents.Dialogs;

public sealed partial class AboutDialog : ContentDialog
{
    public ViewModelAbout ViewModelAbout { get; }

    public AboutDialog()
    {
        ViewModelAbout = App.AppHost!.Services.GetRequiredService<ViewModelAbout>();

        this.InitializeComponent();


        this.DataContext = ViewModelAbout;
    }
}
