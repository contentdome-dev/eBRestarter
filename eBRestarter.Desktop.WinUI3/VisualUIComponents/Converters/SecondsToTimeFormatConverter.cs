using eBRestarter.Presentation.BehavioralComponents.Helpers;
using Microsoft.UI.Xaml.Data;
using System;

namespace eBRestarter.Desktop.WinUI3.VisualUIComponents.Converters;

public sealed partial class SecondsToTimeFormatConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, string language)
    {
        return TimeDisplayHelper.FormatDuration(value);
    }

    public object ConvertBack(object value, Type targetType, object parameter, string language)
    {
        throw new NotImplementedException();
    }
}
