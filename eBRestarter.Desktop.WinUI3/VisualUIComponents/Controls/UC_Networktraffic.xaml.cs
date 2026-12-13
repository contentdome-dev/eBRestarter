using Microsoft.UI.Xaml.Controls;
using eBRestarter.Presentation.UIStateComponents.ViewModels.Components;

namespace eBRestarter.Desktop.WinUI3.VisualUIComponents.Controls;

public sealed partial class UC_Networktraffic : UserControl
{
    public ViewModelNetworkTraffic ViewModelNetworkTraffic { get; }

    public UC_Networktraffic()
    {
        ViewModelNetworkTraffic = App.CreateOwnedViewModel<ViewModelNetworkTraffic>();

        InitializeComponent();

        this.DataContext = ViewModelNetworkTraffic;

        Loaded += (_, _) => ViewModelNetworkTraffic.StartPolling();
        Unloaded += (_, _) => ViewModelNetworkTraffic.StopPolling();
    }
}

