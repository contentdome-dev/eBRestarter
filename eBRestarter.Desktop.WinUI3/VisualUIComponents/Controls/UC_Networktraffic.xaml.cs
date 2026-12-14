using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using eBRestarter.Presentation.UIStateComponents.ViewModels.Components;

namespace eBRestarter.Desktop.WinUI3.VisualUIComponents.Controls;

public sealed partial class UC_Networktraffic : UserControl
{
    public UC_Networktraffic()
    {
        ViewModelNetworkTraffic = App.CreateOwnedViewModel<ViewModelNetworkTraffic>();

        InitializeComponent();

        DataContext = ViewModelNetworkTraffic;

        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
    }

    public ViewModelNetworkTraffic ViewModelNetworkTraffic { get; }

    private void OnLoaded(object sender, RoutedEventArgs eventArgs)
    {
        ViewModelNetworkTraffic.StartPolling();
    }

    private void OnUnloaded(object sender, RoutedEventArgs eventArgs)
    {
        ViewModelNetworkTraffic.StopPolling();
    }
}
