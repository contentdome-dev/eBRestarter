using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using eBRestarter.Presentation.BehavioralComponents.Helpers;

namespace eBRestarter.Desktop.WinUI3.VisualUIComponents.Pages;

public sealed partial class P_Options : Page
{
    public P_Options()
    {
        InitializeComponent();
    }

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);

        if (NavigationParameterHelper.TryGetIndex(e.Parameter, out int index))
        {
            UcOptions.SelectSection(index);
        }
    }
}
