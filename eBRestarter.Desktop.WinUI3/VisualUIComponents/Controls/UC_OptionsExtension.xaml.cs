using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml.Controls;
using eBRestarter.Presentation.UIStateComponents.ViewModels.Pages;

namespace eBRestarter.Desktop.WinUI3.VisualUIComponents.Controls;

/// <summary>
/// Browser extension: installation steps for Chrome and the configuration the extension reads.
/// </summary>
public sealed partial class UC_OptionsExtension : UserControl
{
    public UC_OptionsExtension()
    {
        ViewModel = App.AppHost!.Services.GetRequiredService<ViewModelOptionsExtension>();

        InitializeComponent();
    }

    public ViewModelOptionsExtension ViewModel { get; }
}
