using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml.Controls;
using eBRestarter.Presentation.UIStateComponents.ViewModels.Dialogs;

namespace eBRestarter.Desktop.WinUI3.VisualUIComponents.Dialogs;

public sealed partial class ActivateApiDialog : ContentDialog
{
    public ViewModelActivateApi ViewModelActivateApi { get; }

    public ActivateApiDialog()
    {
        ViewModelActivateApi = App.AppHost!.Services.GetRequiredService<ViewModelActivateApi>();

        InitializeComponent();


        this.DataContext = ViewModelActivateApi;
    }
}
