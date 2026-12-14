using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using eBRestarter.Presentation.UIStateComponents.ViewModels.Components;

namespace eBRestarter.Desktop.WinUI3.VisualUIComponents.Controls;

/// <summary>
/// Restarter agent card of the overview: status, countdown of the current phase and the start/stop action.
/// </summary>
public sealed partial class UC_RestartTask : UserControl
{
    private const string RunningButtonStyleKey = "DefaultButtonStyle";
    private const string StoppedButtonStyleKey = "AccentButtonStyle";

    public UC_RestartTask()
    {
        ViewModelRestartTask = App.AppHost!.Services.GetRequiredService<ViewModelRestartTask>();

        InitializeComponent();
    }

    public ViewModelRestartTask ViewModelRestartTask { get; }

    /// <summary>
    /// Starting is the call to action (accent); while the cycle runs, stopping is a normal action.
    /// </summary>
    public static Style StartStopStyle(bool isActive)
    {
        string styleKey = StoppedButtonStyleKey;

        if (isActive)
        {
            styleKey = RunningButtonStyleKey;
        }

        return (Style)Microsoft.UI.Xaml.Application.Current.Resources[styleKey];
    }
}
