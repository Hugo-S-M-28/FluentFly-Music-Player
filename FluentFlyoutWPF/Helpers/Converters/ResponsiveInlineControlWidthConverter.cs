using System;
using System.Globalization;
using System.Windows.Data;
using FluentFlyoutWPF.Helpers.Utils;

namespace FluentFlyoutWPF.Helpers.Converters;

#region Responsive Inline Control Width Converter

public class ResponsiveInlineControlWidthConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is double width && double.IsFinite(width) && width > 0)
        {
            string mode = (parameter as string ?? string.Empty).Trim().ToLowerInvariant();

            double target = mode switch
            {
                "compact" => width switch
                {
                    < 900 => 120.0,
                    < 1400 => 150.0,
                    _ => 180.0
                },
                "wide" => width switch
                {
                    < 900 => 220.0,
                    < 1400 => 320.0,
                    _ => 420.0
                },
                _ => width switch
                {
                    < 900 => 160.0,
                    < 1400 => 220.0,
                    _ => 300.0
                }
            };

            double pageMargin = ResponsiveLayoutMetrics.GetPageMargin(width);
            return Math.Min(target, Math.Max(0, width - (pageMargin * 2)));
        }

        return 180.0;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        throw new NotImplementedException();
}

#endregion
