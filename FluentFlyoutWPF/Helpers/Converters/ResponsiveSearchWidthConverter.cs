using System;
using System.Globalization;
using System.Windows.Data;
using FluentFlyoutWPF.Helpers.Utils;

namespace FluentFlyoutWPF.Helpers.Converters;

#region Responsive Search Width Converter

public class ResponsiveSearchWidthConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is double width && double.IsFinite(width) && width > 0)
        {
            double target = width switch
            {
                < 900 => width - 260.0,
                < 1400 => width * 0.28,
                _ => width * 0.24
            };

            double pageMargin = ResponsiveLayoutMetrics.GetPageMargin(width);
            double available = Math.Max(0, width - (pageMargin * 2));
            double minimum = Math.Min(220, available);
            return Math.Clamp(target, minimum, Math.Min(520, available));
        }

        return 360.0;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        throw new NotImplementedException();
}

#endregion
