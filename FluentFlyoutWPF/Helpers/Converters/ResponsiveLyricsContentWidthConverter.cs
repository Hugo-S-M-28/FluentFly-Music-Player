using System;
using System.Globalization;
using System.Windows.Data;

namespace FluentFlyoutWPF.Helpers.Converters;

#region Responsive Lyrics Content Width Converter

public class ResponsiveLyricsContentWidthConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is double width && double.IsFinite(width) && width > 0)
        {
            double padding = parameter != null
                ? System.Convert.ToDouble(parameter, culture)
                : 72.0;

            double targetWidth = Math.Max(0, width - padding);
            double minimum = Math.Min(280, targetWidth);
            return Math.Clamp(targetWidth, minimum, 800.0);
        }

        return 640.0;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        throw new NotImplementedException();
}

#endregion
