using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml.Controls;
using eBRestarter.Presentation.UIStateComponents.ViewModels.Components;

namespace eBRestarter.Desktop.WinUI3.VisualUIComponents.Controls;

/// <summary>
/// Compact status of the restarter agent in the navigation pane, visible on every page.
/// </summary>
public sealed partial class UC_RestartAgent : UserControl
{
    public UC_RestartAgent()
    {
        ViewModelRestartTask = App.AppHost!.Services.GetRequiredService<ViewModelRestartTask>();

        InitializeComponent();
    }

    public ViewModelRestartTask ViewModelRestartTask { get; }
}
