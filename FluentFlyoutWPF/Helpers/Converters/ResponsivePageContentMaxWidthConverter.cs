using System;
using System.Globalization;
using System.Windows.Data;

namespace FluentFlyoutWPF.Helpers.Converters;

#region Responsive Page Content Max Width Converter

public class ResponsivePageContentMaxWidthConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is double width && double.IsFinite(width))
        {
            if (width <= 0)
            {
                return 1280.0;
            }

            double sideGutter = width switch
            {
                < 900 => 20.0,
                < 1400 => 32.0,
                _ => 48.0
            };

            double target = Math.Max(0, width - (sideGutter * 2));
            return Math.Min(target, 1280.0);
        }

        return 1280.0;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        throw new NotImplementedException();
}

#endregion
