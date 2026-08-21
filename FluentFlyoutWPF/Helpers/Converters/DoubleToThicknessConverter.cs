using System;
using System.Globalization;
using System.Windows;
using System.Windows.Data;

namespace FluentFlyoutWPF.Helpers.Converters;

#region Double To Thickness Converter

/// <summary>
/// Converts the scalar page spacing calculated by a layout model into a
/// uniform WPF margin, keeping responsive measurements out of the view.
/// </summary>
public sealed class DoubleToThicknessConverter : IValueConverter
{
    #region Numeric To Uniform Thickness Conversion

    public object Convert(
        object? value,
        Type targetType,
        object? parameter,
        CultureInfo culture)
    {
        double spacing = value switch
        {
            double number when double.IsFinite(number) => Math.Max(0, number),
            float number when float.IsFinite(number) => Math.Max(0, number),
            int number => Math.Max(0, number),
            _ => 0
        };

        return new Thickness(spacing);
    }

    public object ConvertBack(
        object? value,
        Type targetType,
        object? parameter,
        CultureInfo culture) =>
        Binding.DoNothing;

    #endregion
}

#endregion
