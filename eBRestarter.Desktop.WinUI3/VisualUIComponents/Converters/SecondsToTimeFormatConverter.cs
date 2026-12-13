using System;

using Microsoft.UI.Xaml.Data;
using eBRestarter.Presentation.BehavioralComponents.Helpers;

namespace eBRestarter.Desktop.WinUI3.VisualUIComponents.Converters;

public sealed class SecondsToTimeFormatConverter : IValueConverter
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
