using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml.Controls;
using eBRestarter.Presentation.UIStateComponents.ViewModels.Components;
using eBRestarter.Presentation.UIStateComponents.ViewModels.Pages;

namespace eBRestarter.Desktop.WinUI3.VisualUIComponents.Controls;

/// <summary>
/// Browser dashlet: the supported browsers as tiles, the one in use highlighted, and the eBesucher add-on.
/// </summary>
public sealed partial class UC_InstalledBrowsers : UserControl
{
    public UC_InstalledBrowsers()
    {
        ViewModelInstalledBrowsers = App.AppHost!.Services.GetRequiredService<ViewModelInstalledBrowsers>();
        ViewModelRestarterProperties = App.AppHost!.Services.GetRequiredService<ViewModelRestarterProperties>();

        InitializeComponent();
    }

    public ViewModelInstalledBrowsers ViewModelInstalledBrowsers { get; }

    public ViewModelRestarterProperties ViewModelRestarterProperties { get; }
}
