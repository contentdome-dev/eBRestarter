using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml.Controls;
using eBRestarter.Presentation.UIStateComponents.ViewModels.Pages;

namespace eBRestarter.Desktop.WinUI3.VisualUIComponents.Controls;

public sealed partial class UC_OptionsGeneral : UserControl
{
    public ViewModelOptionsGeneral ViewModel { get; }

    public UC_OptionsGeneral()
    {
        ViewModel = App.AppHost!.Services.GetRequiredService<ViewModelOptionsGeneral>();

        InitializeComponent();
        this.DataContext = ViewModel;
    }
}
