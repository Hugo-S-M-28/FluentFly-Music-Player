using System;
using System.Globalization;
using System.Windows;
using System.Windows.Data;

namespace FluentFlyoutWPF.Helpers.Converters;

#region Sensitivity To Grid Length Converter

public class SensitivityToGridLengthConverter : IValueConverter
{
    #region Sensitivity Decibel Math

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

    #endregion
}

#endregion

#region Peak Level To Grid Length Converter

public class PeakLevelToGridLengthConverter : IValueConverter
{
    #region Peak Level Decibel Math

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

    #endregion
}

#endregion
