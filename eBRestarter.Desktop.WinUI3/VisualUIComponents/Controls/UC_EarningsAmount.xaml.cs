using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace eBRestarter.Desktop.WinUI3.VisualUIComponents.Controls;

/// <summary>
/// Earnings of one period (today, month or year) in eBesucher points (BTP).
/// </summary>
public sealed partial class UC_EarningsAmount : UserControl
{
    public static readonly DependencyProperty EarningsAmountProperty =
        DependencyProperty.Register(
            nameof(EarningsAmount),
            typeof(string),
            typeof(UC_EarningsAmount),
            new PropertyMetadata(string.Empty));

    public static readonly DependencyProperty HeaderTitleEarningsProperty =
        DependencyProperty.Register(
            nameof(HeaderTitleEarnings),
            typeof(string),
            typeof(UC_EarningsAmount),
            new PropertyMetadata(string.Empty));

    public UC_EarningsAmount()
    {
        InitializeComponent();
    }

    public string EarningsAmount
    {
        get { return (string)GetValue(EarningsAmountProperty); }
        set { SetValue(EarningsAmountProperty, value); }
    }

    public string HeaderTitleEarnings
    {
        get { return (string)GetValue(HeaderTitleEarningsProperty); }
        set { SetValue(HeaderTitleEarningsProperty, value); }
    }
}
