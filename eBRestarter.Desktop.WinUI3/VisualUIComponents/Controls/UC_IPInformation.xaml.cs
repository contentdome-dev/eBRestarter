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
    private const string HiddenValueMask = "••••••••";
    private const string HideGlyph = "";
    private const string ShowGlyph = "";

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
        get => (bool)GetValue(AreDetailsVisibleProperty);
        set => SetValue(AreDetailsVisibleProperty, value);
    }

    public ViewModelGeneralOverview ViewModelGeneralOverview { get; }

    public static string DetailsButtonLabel(bool areDetailsVisible, string showText, string hideText) => areDetailsVisible ? hideText : showText;

    public static string DetailsGlyph(bool areDetailsVisible) => areDetailsVisible ? HideGlyph : ShowGlyph;

    public static string MaskUnless(string? value, bool isVisible) => isVisible ? value ?? string.Empty : HiddenValueMask;

    private void DetailsButton_Click(object sender, RoutedEventArgs eventArgs) => AreDetailsVisible = !AreDetailsVisible;
}
