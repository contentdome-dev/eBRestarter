using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml.Controls;
using eBRestarter.Presentation.UIStateComponents.ViewModels.Pages;

namespace eBRestarter.Desktop.WinUI3.VisualUIComponents.Controls;

public sealed partial class UC_IPInformation : UserControl
{
    public ViewModelGeneralOverview ViewModelGeneralOverview { get; }

    public UC_IPInformation()
    {
        ViewModelGeneralOverview = App.AppHost!.Services.GetRequiredService<ViewModelGeneralOverview>();

        InitializeComponent();
    }
}
