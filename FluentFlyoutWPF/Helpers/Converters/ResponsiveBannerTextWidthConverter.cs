using System;
using System.Globalization;
using System.Windows.Data;

namespace FluentFlyoutWPF.Helpers.Converters;

#region Responsive Banner Text Width Converter

public class ResponsiveBannerTextWidthConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is double width && double.IsFinite(width) && width > 0)
        {
            double target = width switch
            {
                < 760 => width - 32.0,
                < 1200 => width * 0.58,
                _ => width * 0.5
            };

            double available = Math.Max(0, width - 32);
            double minimum = Math.Min(260, available);
            return Math.Clamp(target, minimum, Math.Min(840, available));
        }

        return 450.0;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        throw new NotImplementedException();
}

#endregion
