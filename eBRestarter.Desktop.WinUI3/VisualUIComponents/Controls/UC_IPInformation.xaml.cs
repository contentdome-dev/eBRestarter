using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using eBRestarter.Presentation.UIStateComponents.ViewModels.Pages;

namespace eBRestarter.Desktop.WinUI3.VisualUIComponents.Controls;

/// <summary>
/// Public IP address, host and location of the connection; the values stay masked until the user reveals them.
/// </summary>
public sealed partial class UC_IPInformation : UserControl
{
    public static readonly DependencyProperty AreDetailsVisibleProperty =
        DependencyProperty.Register(
            nameof(AreDetailsVisible),
            typeof(bool),
            typeof(UC_IPInformation),
            new PropertyMetadata(false));

    public UC_IPInformation()
    {
        ViewModelGeneralOverview = App.AppHost!.Services.GetRequiredService<ViewModelGeneralOverview>();

        InitializeComponent();
    }

    public bool AreDetailsVisible
    {
        get { return (bool)GetValue(AreDetailsVisibleProperty); }
        set { SetValue(AreDetailsVisibleProperty, value); }
    }

    public ViewModelGeneralOverview ViewModelGeneralOverview { get; }

    private void DetailsButton_Click(object sender, RoutedEventArgs eventArgs)
    {
        AreDetailsVisible = !AreDetailsVisible;
    }
}
