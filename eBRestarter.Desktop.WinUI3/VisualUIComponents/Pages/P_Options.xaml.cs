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

    protected override void OnNavigatedTo(NavigationEventArgs navigationEventArgs)
    {
        base.OnNavigatedTo(navigationEventArgs);

        if (NavigationParameterHelper.TryGetIndex(navigationEventArgs.Parameter, out int index))
        {
            UcOptions.SelectSection(index);
        }
    }
}
