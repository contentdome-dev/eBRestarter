using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml.Controls;
using eBRestarter.Presentation.UIStateComponents.ViewModels.Pages;

namespace eBRestarter.Desktop.WinUI3.VisualUIComponents.Controls;

public sealed partial class UC_Infocenter : UserControl
{
    public ViewModelInfocenter ViewModelInfocenter { get; }

    public UC_Infocenter()
    {
        ViewModelInfocenter = App.AppHost!.Services.GetRequiredService<ViewModelInfocenter>();

        InitializeComponent();


        this.DataContext = ViewModelInfocenter;
    }
}
