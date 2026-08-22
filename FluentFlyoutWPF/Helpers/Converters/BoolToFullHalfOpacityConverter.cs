using System;
using System.Globalization;
using System.Windows.Data;

namespace FluentFlyoutWPF.Helpers.Converters;

#region Boolean To Full/Half Opacity Converter

public class BoolToFullHalfOpacityConverter : IValueConverter
{
    public double TrueValue { get; set; } = 1;
    public double FalseValue { get; set; } = 0.5;

    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value == null) return FalseValue;
        if (value is bool boolValue)
        {
            return boolValue ? TrueValue : FalseValue;
        }
        return FalseValue;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is double opacity)
        {
            return opacity == TrueValue;
        }
        return false;
    }
}

#endregion
