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
    private const double InactiveCountdownOpacity = 0.45;
    private const string RunningButtonStyleKey = "DefaultButtonStyle";
    private const string StartGlyph = "";
    private const string StopGlyph = "";
    private const string StoppedButtonStyleKey = "AccentButtonStyle";

    public UC_RestartTask()
    {
        ViewModelRestartTask = App.AppHost!.Services.GetRequiredService<ViewModelRestartTask>();

        InitializeComponent();
    }

    public ViewModelRestartTask ViewModelRestartTask { get; }

    /// <summary>
    /// A stopped agent shows a dimmed countdown, so the zero does not read as an imminent restart.
    /// </summary>
    public static double CountdownOpacity(bool isActive) => isActive ? 1 : InactiveCountdownOpacity;

    public static string StartStopGlyph(bool isActive) => isActive ? StopGlyph : StartGlyph;

    public static string StartStopLabel(bool isActive, string startText, string stopText) => isActive ? stopText : startText;

    /// <summary>
    /// Starting is the call to action (accent); while the cycle runs, stopping is a normal action.
    /// </summary>
    public static Style StartStopStyle(bool isActive) =>
        (Style)Application.Current.Resources[isActive ? RunningButtonStyleKey : StoppedButtonStyleKey];
}
