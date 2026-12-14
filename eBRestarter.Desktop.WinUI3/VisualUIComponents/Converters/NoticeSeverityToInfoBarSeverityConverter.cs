using eBRestarter.Presentation.ObjectArchetypes.Enums;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Data;
using System;

namespace eBRestarter.Desktop.WinUI3.VisualUIComponents.Converters;

/// <summary>
/// Maps the framework-neutral <see cref="NoticeSeverity"/> of the ViewModels to the WinUI <see cref="InfoBarSeverity"/>.
/// </summary>
public sealed partial class NoticeSeverityToInfoBarSeverityConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, string language)
    {
        return value switch
        {
            NoticeSeverity.Success => InfoBarSeverity.Success,
            NoticeSeverity.Warning => InfoBarSeverity.Warning,
            NoticeSeverity.Error => InfoBarSeverity.Error,
            _ => InfoBarSeverity.Informational,
        };
    }

    public object ConvertBack(object value, Type targetType, object parameter, string language)
    {
        throw new NotSupportedException();
    }
}
