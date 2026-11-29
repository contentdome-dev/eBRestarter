using System.Globalization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml.Controls;
using eBRestarter.Presentation.UIStateComponents.ViewModels.Components;
using eBRestarter.Presentation.UIStateComponents.ViewModels.Pages;

namespace eBRestarter.Desktop.WinUI3.VisualUIComponents.Controls;

/// <summary>
/// General options: Windows integration, appearance, updates and the storage location.
/// </summary>
public sealed partial class UC_OptionsGeneral : UserControl
{
    private const string FullHourFormat = "{0:00}:00";

    public UC_OptionsGeneral()
    {
        ViewModel = App.AppHost!.Services.GetRequiredService<ViewModelOptionsGeneral>();
        UpdateCheck = App.AppHost!.Services.GetRequiredService<ViewModelUpdateCheck>();

        InitializeComponent();
    }

    public ViewModelUpdateCheck UpdateCheck { get; }

    public ViewModelOptionsGeneral ViewModel { get; }

    public static string FormatHour(int hour) => string.Format(CultureInfo.CurrentCulture, FullHourFormat, hour);
}
