using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml.Controls;
using eBRestarter.Presentation.UIStateComponents.ViewModels.Components;
using eBRestarter.Presentation.UIStateComponents.ViewModels.Pages;

namespace eBRestarter.Desktop.WinUI3.VisualUIComponents.Controls;

/// <summary>
/// Cleanup dashlet: the next scheduled cleanup, its interval and a manual cleanup.
/// </summary>
public sealed partial class UC_BrowserCleanup : UserControl
{
    public UC_BrowserCleanup()
    {
        ViewModelRestarterProperties = App.AppHost!.Services.GetRequiredService<ViewModelRestarterProperties>();
        ViewModelRestartTask = App.AppHost!.Services.GetRequiredService<ViewModelRestartTask>();

        InitializeComponent();
    }

    public ViewModelRestarterProperties ViewModelRestarterProperties { get; }

    public ViewModelRestartTask ViewModelRestartTask { get; }
}
