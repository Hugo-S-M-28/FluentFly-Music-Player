using System;
using System.Globalization;
using System.Windows;
using System.Windows.Data;

namespace FluentFlyoutWPF.Helpers.Converters;

#region Sensitivity To Grid Length Converter

public class SensitivityToGridLengthConverter : IValueConverter
{
    public object Convert(
        object value,
        Type targetType,
        object parameter,
        CultureInfo culture)
    {
        if (value is int sensitivity)
        {
            float minDb = -20f - (sensitivity * 8f);
            float level = (minDb + 100f) / 110f * 100f;

            if (level < 0) level = 0;
            if (level > 100) level = 100;

            return new GridLength(level, GridUnitType.Star);
        }

        return new GridLength(0, GridUnitType.Star);
    }

    public object ConvertBack(
        object value,
        Type targetType,
        object parameter,
        CultureInfo culture) =>
        throw new NotImplementedException();
}

#endregion
