using System.Globalization;
using System.Windows;
using System.Windows.Data;
using FluentFlyoutWPF.Models.PagesModels;

namespace FluentFlyoutWPF.Helpers.Converters;

public sealed class LibraryAppearancePreviewValueConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        double numericValue = value is double candidate ? candidate : double.NaN;
        return (parameter as string) switch
        {
            "Grid" => LibraryAppearanceRules.GetGridPreviewSize(numericValue),
            "Track" => LibraryAppearanceRules.GetTrackPreviewSize(numericValue),
            "Corner" => LibraryAppearanceRules.GetCornerPreviewRadius(numericValue),
            _ => DependencyProperty.UnsetValue
        };
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}

public sealed class LibraryAppearanceIsModifiedConverter : IMultiValueConverter
{
    public object Convert(object[] values, Type targetType, object parameter, CultureInfo culture)
    {
        if (values.Length < 3 ||
            values[0] is not double gridItemSize ||
            values[1] is not double trackIconSize ||
            values[2] is not double cornerRadius)
        {
            return false;
        }

        return !LibraryAppearanceRules.IsDefault(new LibraryAppearanceProfile(
            gridItemSize,
            trackIconSize,
            cornerRadius));
    }

    public object[] ConvertBack(object value, Type[] targetTypes, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}

public sealed class ProportionalCornerRadiusConverter : IMultiValueConverter
{
    public object Convert(object[] values, Type targetType, object parameter, CultureInfo culture)
    {
        double cornerRadius = LibraryAppearanceRules.DefaultCornerRadius;
        double referenceSize = LibraryAppearanceRules.DefaultTrackIconSize;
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
            return targetType == typeof(CornerRadius) ? new CornerRadius(0) : 0.0;
        }

        double scaled = LibraryAppearanceRules.ScaleCornerRadius(cornerRadius, referenceSize, targetSize);
        return targetType == typeof(CornerRadius) ? new CornerRadius(scaled) : scaled;
    }

    public object[] ConvertBack(object value, Type[] targetTypes, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
