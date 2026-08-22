using System;
using System.Globalization;
using System.Windows;
using System.Windows.Data;
using FluentFlyoutWPF.Helpers.Utils;

namespace FluentFlyoutWPF.Helpers.Converters;

#region Responsive Page Margin Converter

public class ResponsivePageMarginConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is double width && double.IsFinite(width) && width > 0)
        {
            return new Thickness(ResponsiveLayoutMetrics.GetPageMargin(width));
        }

        return new Thickness(24);
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        throw new NotImplementedException();
}

#endregion
