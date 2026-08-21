using FluentFlyoutWPF.Models.PagesModels;
using System;
using System.Globalization;
using System.Windows;
using System.Windows.Data;

namespace FluentFlyoutWPF.Helpers.Converters;

#region Library Appearance Preview Value Converter

public sealed class LibraryAppearancePreviewValueConverter : IValueConverter
{
    #region Preview Sizing Math

    public object Convert(
        object value,
        Type targetType,
        object parameter,
        CultureInfo culture)
    {
        double numericValue =
            value is double candidate ? candidate : double.NaN;

        return (parameter as string) switch
        {
            "Grid" => LibraryAppearanceRules.GetGridPreviewSize(numericValue),
            "Track" => LibraryAppearanceRules.GetTrackPreviewSize(numericValue),
            "Corner" => LibraryAppearanceRules.GetCornerPreviewRadius(numericValue),
            _ => DependencyProperty.UnsetValue
        };
    }

    public object ConvertBack(
        object value,
        Type targetType,
        object parameter,
        CultureInfo culture) =>
        throw new NotSupportedException();

    #endregion
}

#endregion

#region Library Appearance Profile Modified Converter

public sealed class LibraryAppearanceIsModifiedConverter : IMultiValueConverter
{
    #region Profile Modification Check

    public object Convert(
        object[] values,
        Type targetType,
        object parameter,
        CultureInfo culture)
    {
        if (values.Length < 3 ||
            values[0] is not double gridItemSize ||
            values[1] is not double trackIconSize ||
            values[2] is not double cornerRadius)
        {
            return false;
        }

        return !LibraryAppearanceRules.IsDefault(
            new LibraryAppearanceProfile(
                gridItemSize,
                trackIconSize,
                cornerRadius));
    }

    public object[] ConvertBack(
        object value,
        Type[] targetTypes,
        object parameter,
        CultureInfo culture) =>
        throw new NotSupportedException();

    #endregion
}

#endregion

#region Proportional Corner Radius Converter

public sealed class ProportionalCornerRadiusConverter : IMultiValueConverter
{
    #region Proportional Radius Scaling Math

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

    #endregion
}

#endregion
