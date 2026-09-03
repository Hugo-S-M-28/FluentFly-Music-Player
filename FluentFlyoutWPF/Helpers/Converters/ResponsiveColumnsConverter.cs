using System;
using System.Globalization;
using System.Windows.Data;
using FluentFlyoutWPF.Helpers.Utils;

namespace FluentFlyoutWPF.Helpers.Converters;

#region Responsive Columns Converter

public class ResponsiveColumnsConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        return value is double width
            ? ResponsiveLayoutMetrics.ResolveGridColumns(width)
            : 5;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        throw new NotImplementedException();
}

#endregion
