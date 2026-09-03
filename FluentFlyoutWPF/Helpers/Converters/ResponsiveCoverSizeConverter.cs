using System;
using System.Globalization;
using System.Windows.Data;
using FluentFlyoutWPF.Helpers.Utils;

namespace FluentFlyoutWPF.Helpers.Converters;

#region Responsive Cover Size Converter

public class ResponsiveCoverSizeConverter : IMultiValueConverter
{
    public object Convert(object[] values, Type targetType, object parameter, CultureInfo culture)
    {
        if (values.Length >= 2 &&
            values[0] is double width &&
            values[1] is double height &&
            double.IsFinite(width) &&
            double.IsFinite(height) &&
            width > 0 &&
            height > 0)
        {
            bool isCompact = ResponsiveLayoutMetrics.IsCompactLayout(width);
            double effectiveHeight = isCompact
                ? Math.Max(120.0, (height * 0.50) - 72.0)
                : height;
            double sizeByHeight = effectiveHeight * (isCompact ? 0.86 : 0.42);
            double sizeByWidth = width * (isCompact ? 0.48 : 0.28);
            
            double targetSize = Math.Min(sizeByHeight, sizeByWidth);
            
            double maximumAvailable = Math.Max(0, Math.Min(width - 32, height - 32));
            double minimum = Math.Min(120, maximumAvailable);
            double maximum = Math.Min(340, maximumAvailable);

            return Math.Clamp(targetSize, minimum, maximum);
        }
        return 300.0;
    }

    public object[] ConvertBack(object value, Type[] targetTypes, object parameter, CultureInfo culture) =>
        throw new NotImplementedException();
}

#endregion
