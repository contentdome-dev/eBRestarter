using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using eBRestarter.Presentation.ObjectArchetypes.Enums;

namespace eBRestarter.Desktop.WinUI3.VisualUIComponents.Controls;

/// <summary>
/// Short status text with a colored dot; the colors come from the semantic theme brushes of the severity.
/// </summary>
public sealed partial class UC_StatusPill : UserControl
{
    public static readonly DependencyProperty SeverityProperty =
        DependencyProperty.Register(
            nameof(Severity),
            typeof(NoticeSeverity),
            typeof(UC_StatusPill),
            new PropertyMetadata(NoticeSeverity.Informational, OnSeverityChanged));

    public static readonly DependencyProperty TextProperty =
        DependencyProperty.Register(
            nameof(Text),
            typeof(string),
            typeof(UC_StatusPill),
            new PropertyMetadata(string.Empty));

    public UC_StatusPill()
    {
        InitializeComponent();

        Loaded += OnLoaded;
    }

    public NoticeSeverity Severity
    {
        get { return (NoticeSeverity)GetValue(SeverityProperty); }
        set { SetValue(SeverityProperty, value); }
    }

    public string Text
    {
        get { return (string)GetValue(TextProperty); }
        set { SetValue(TextProperty, value); }
    }

    private static void OnSeverityChanged(DependencyObject sender, DependencyPropertyChangedEventArgs eventArgs)
    {
        if (sender is UC_StatusPill statusPill)
        {
            statusPill.ApplySeverity(useTransitions: true);
        }
    }

    private void ApplySeverity(bool useTransitions)
    {
        VisualStateManager.GoToState(this, Severity.ToString(), useTransitions);
    }

    private void OnLoaded(object sender, RoutedEventArgs eventArgs)
    {
        ApplySeverity(useTransitions: false);
    }
}
