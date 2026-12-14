using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace eBRestarter.Desktop.WinUI3.VisualUIComponents.Controls;

/// <summary>
/// Options page with its three sections: general, API access and browser extension.
/// </summary>
public sealed partial class UC_Options : UserControl
{
    private readonly UIElement[] _sections;

    public UC_Options()
    {
        InitializeComponent();

        _sections = [GeneralSection, ApiSection, ExtensionSection];

        SectionSelector.SelectedItem = SectionSelector.Items[0];
    }

    /// <summary>
    /// Shows a section by its position: 0 general, 1 API access, 2 browser extension.
    /// </summary>
    public void SelectSection(int index)
    {
        if (index >= 0 && index < SectionSelector.Items.Count)
        {
            SectionSelector.SelectedItem = SectionSelector.Items[index];
        }
    }

    private void SectionSelector_SelectionChanged(SelectorBar sender, SelectorBarSelectionChangedEventArgs eventArgs)
    {
        int selectedIndex = sender.Items.IndexOf(sender.SelectedItem);

        for (int index = 0; index < _sections.Length; index++)
        {
            _sections[index].Visibility = index == selectedIndex ? Visibility.Visible : Visibility.Collapsed;
        }

        SectionScrollViewer.ChangeView(null, 0, null, disableAnimation: true);
    }
}
