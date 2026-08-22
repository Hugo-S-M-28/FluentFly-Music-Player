using System;
using System.Globalization;
using System.Windows.Data;

namespace FluentFlyoutWPF.Helpers.Converters;

#region Responsive Line Height Converter

public class ResponsiveLineHeightConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        double fontSize = ResponsiveFontSizeConverter.CalculateFontSize(value, parameter);
        double factor = parameter as string == "full" ? 1.18 : 1.16;
        return Math.Round(fontSize * factor, 1);
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        throw new NotImplementedException();
}

#endregion
