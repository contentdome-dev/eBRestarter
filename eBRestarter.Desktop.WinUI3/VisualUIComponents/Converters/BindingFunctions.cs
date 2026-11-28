using Microsoft.UI.Xaml;

namespace eBRestarter.Desktop.WinUI3.VisualUIComponents.Converters;

/// <summary>
/// Conversions for x:Bind function bindings, so views need no converter instance for them.
/// </summary>
public static class BindingFunctions
{
    public static Visibility CollapsedWhen(bool value) => value ? Visibility.Collapsed : Visibility.Visible;

    public static Visibility CollapsedWhenEmpty(string? text) => string.IsNullOrWhiteSpace(text) ? Visibility.Collapsed : Visibility.Visible;

    public static bool Not(bool value) => !value;
}
