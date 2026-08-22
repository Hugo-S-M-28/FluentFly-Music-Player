using System;
using System.Globalization;
using System.Windows.Data;

namespace FluentFlyoutWPF.Helpers.Converters;

#region Responsive Font Size Converter

public class ResponsiveFontSizeConverter : IValueConverter
{
    public static double CalculateFontSize(object? value, object? parameter)
    {
        if (value is double width && double.IsFinite(width))
        {
            string mode = (parameter as string ?? string.Empty).Trim().ToLowerInvariant();

            double minWidth = 280.0;
            double maxWidth = 1180.0;
            double minSize = 24.0;
            double maxSize = 50.0;

            switch (mode)
            {
                case "full":
                    minSize = 30.0;
                    maxSize = 58.0;
                    break;
                case "compact":
                    minSize = 22.0;
                    maxSize = 42.0;
                    break;
            }

            double clampedWidth = Math.Clamp(width, minWidth, maxWidth);
            double progress = (clampedWidth - minWidth) / (maxWidth - minWidth);
            double size = minSize + ((maxSize - minSize) * progress);

            return Math.Round(size, 1);
        }

        return parameter as string == "full" ? 44.0 : 36.0;
    }

    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) =>
        CalculateFontSize(value, parameter);

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        throw new NotImplementedException();
}

#endregion
