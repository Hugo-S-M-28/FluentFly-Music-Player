using System;
using System.Globalization;
using System.Windows;
using System.Windows.Data;

namespace FluentFlyoutWPF.Helpers.Converters;

#region Peak Level To Grid Length Converter

public class PeakLevelToGridLengthConverter : IValueConverter
{
    public object Convert(
        object value,
        Type targetType,
        object parameter,
        CultureInfo culture)
    {
        if (value is int peak)
        {
            float maxDb = -45f + (peak * 5f);
            float level = (maxDb + 100f) / 110f * 100f;

            if (level < 0) level = 0;
            if (level > 100) level = 100;

            return new GridLength(level, GridUnitType.Star);
        }

        return new GridLength(100, GridUnitType.Star);
    }

    public object ConvertBack(
        object value,
        Type targetType,
        object parameter,
        CultureInfo culture) =>
        throw new NotImplementedException();
}

#endregion
