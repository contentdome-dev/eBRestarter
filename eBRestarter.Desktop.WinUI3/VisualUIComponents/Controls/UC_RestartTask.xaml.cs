using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml.Controls;
using eBRestarter.Presentation.UIStateComponents.ViewModels.Components;

namespace eBRestarter.Desktop.WinUI3.VisualUIComponents.Controls;

public sealed partial class UC_RestartTask : UserControl
{
    public ViewModelRestartTask ViewModelRestartTask { get; }

    public UC_RestartTask()
    {
        ViewModelRestartTask = App.AppHost!.Services.GetRequiredService<ViewModelRestartTask>();

        InitializeComponent();
    }
}
