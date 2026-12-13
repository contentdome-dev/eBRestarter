using Microsoft.UI.Xaml;

namespace eBRestarter.Desktop.WinUI3.VisualUIComponents.Converters;

/// <summary>
/// Conversions for x:Bind function bindings, so views need no converter instance for them.
/// </summary>
public static class BindingFunctions
{
    public static Visibility CollapsedWhen(bool value)
    {
        if (value)
        {
            return Visibility.Collapsed;
        }

        return Visibility.Visible;
    }

    public static Visibility CollapsedWhenEmpty(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return Visibility.Collapsed;
        }

        return Visibility.Visible;
    }

    public static bool Not(bool value)
    {
        return value is false;
    }
}
