using System;
using System.Globalization;
using System.Windows.Data;

namespace FluentFlyoutWPF.Helpers.Converters;

#region Responsive Columns Converter

public class ResponsiveColumnsConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is double width)
        {
            if (width < 540) return 1;
            if (width < 800) return 2;
            if (width < 1100) return 3;
            return 5;
        }
        return 5;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        throw new NotImplementedException();
}

#endregion
