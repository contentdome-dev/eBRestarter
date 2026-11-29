using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml.Controls;
using eBRestarter.Presentation.UIStateComponents.ViewModels.Components;
using eBRestarter.Presentation.UIStateComponents.ViewModels.Pages;

namespace eBRestarter.Desktop.WinUI3.VisualUIComponents.Controls;

/// <summary>
/// Info center: app version with the update check, PC details to copy, browser download pages and credits.
/// </summary>
public sealed partial class UC_Infocenter : UserControl
{
    public UC_Infocenter()
    {
        ViewModelInfocenter = App.AppHost!.Services.GetRequiredService<ViewModelInfocenter>();
        UpdateCheck = App.AppHost!.Services.GetRequiredService<ViewModelUpdateCheck>();

        InitializeComponent();
    }

    public ViewModelUpdateCheck UpdateCheck { get; }

    public ViewModelInfocenter ViewModelInfocenter { get; }
}
