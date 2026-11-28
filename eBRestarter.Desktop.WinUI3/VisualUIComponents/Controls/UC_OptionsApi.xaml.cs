using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml.Controls;
using eBRestarter.Presentation.UIStateComponents.ViewModels.Pages;

namespace eBRestarter.Desktop.WinUI3.VisualUIComponents.Controls;

/// <summary>
/// API access: connection state of the eBesucher API with the action that fits it.
/// </summary>
public sealed partial class UC_OptionsApi : UserControl
{
    public UC_OptionsApi()
    {
        ViewModel = App.AppHost!.Services.GetRequiredService<ViewModelOptionsApi>();

        InitializeComponent();
    }

    public ViewModelOptionsApi ViewModel { get; }
}
