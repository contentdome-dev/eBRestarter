using Microsoft.UI.Xaml.Controls;
using Microsoft.Xaml.Interactivity;
using eBRestarter.Presentation.BehavioralComponents.Helpers;

namespace eBRestarter.Desktop.WinUI3.BehavioralComponents.Behaviors;

public sealed class TextBoxNumericOnlyBehavior : Behavior<TextBox>
{
    protected override void OnAttached()
    {
        base.OnAttached();
        AssociatedObject.TextChanging += OnTextChanging;
    }

    protected override void OnDetaching()
    {
        base.OnDetaching();
        AssociatedObject.TextChanging -= OnTextChanging;
    }

    private static void OnTextChanging(TextBox sender, TextBoxTextChangingEventArgs args)
    {
        if (NumericInputHelper.TryRemoveNonDigits(sender.Text, sender.SelectionStart, out string digits, out int caret))
        {
            sender.Text = digits;
            sender.SelectionStart = caret;
        }
    }
}
