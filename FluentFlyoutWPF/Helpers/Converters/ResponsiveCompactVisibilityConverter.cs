using System;
using System.Globalization;
using System.Windows;
using System.Windows.Data;

namespace FluentFlyoutWPF.Helpers.Converters;

#region Responsive Compact Visibility Converter

public class ResponsiveCompactVisibilityConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is double width)
        {
            bool collapseWhenCompact = !string.Equals(parameter as string, "inverse", StringComparison.OrdinalIgnoreCase);
            bool isCompact = width < 300;

            if (collapseWhenCompact)
            {
                return isCompact ? Visibility.Collapsed : Visibility.Visible;
            }

            return isCompact ? Visibility.Visible : Visibility.Collapsed;
        }

        return Visibility.Visible;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        throw new NotImplementedException();
}

#endregion
