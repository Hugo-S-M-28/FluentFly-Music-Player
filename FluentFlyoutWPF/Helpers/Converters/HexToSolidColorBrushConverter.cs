using System;
using System.Globalization;
using System.Windows.Data;
using System.Windows.Media;
using FluentFlyoutWPF.Helpers.Utils;

namespace FluentFlyoutWPF.Helpers.Converters;

#region Hex To SolidColorBrush Converter

public sealed class HexToSolidColorBrushConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is string hex && AccentColorResolver.TryParseCustomAccent(hex, out SolidColorBrush? brush) && brush != null)
        {
            return brush;
        }

        return ThemeResourceHelper.GetSecondaryTextSolidBrush();
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is SolidColorBrush brush)
        {
            return $"#{brush.Color.A:X2}{brush.Color.R:X2}{brush.Color.G:X2}{brush.Color.B:X2}";
        }

        return string.Empty;
    }
}

#endregion
