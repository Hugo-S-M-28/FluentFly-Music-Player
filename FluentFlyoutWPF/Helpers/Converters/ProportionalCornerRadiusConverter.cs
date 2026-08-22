using System;
using System.Globalization;
using System.Windows;
using System.Windows.Data;
using FluentFlyoutWPF.Models.PagesModels;

namespace FluentFlyoutWPF.Helpers.Converters;

#region Proportional Corner Radius Converter

public sealed class ProportionalCornerRadiusConverter : IMultiValueConverter
{
    public object Convert(
        object[] values,
        Type targetType,
        object parameter,
        CultureInfo culture)
    {
        double cornerRadius =
            LibraryAppearanceRules.DefaultCornerRadius;

        double referenceSize =
            LibraryAppearanceRules.DefaultTrackIconSize;

        double targetSize = double.NaN;

        if (values.Length >= 1 && values[0] is double cr && double.IsFinite(cr))
        {
            cornerRadius = cr;
        }

        if (values.Length >= 3 && values[1] is double refSize && double.IsFinite(refSize))
        {
            referenceSize = refSize;

            if (values[2] is double ts && double.IsFinite(ts))
            {
                targetSize = ts;
            }
        }
        else if (values.Length >= 2 && values[1] is double ts && double.IsFinite(ts))
        {
            targetSize = ts;
        }

        if (!double.IsFinite(targetSize) || targetSize <= 0)
        {
            return targetType == typeof(CornerRadius)
                ? new CornerRadius(0)
                : 0.0;
        }

        double scaled =
            LibraryAppearanceRules.ScaleCornerRadius(
                cornerRadius,
                referenceSize,
                targetSize);

        return targetType == typeof(CornerRadius)
            ? new CornerRadius(scaled)
            : scaled;
    }

    public object[] ConvertBack(
        object value,
        Type[] targetTypes,
        object parameter,
        CultureInfo culture) =>
        throw new NotSupportedException();
}

#endregion
